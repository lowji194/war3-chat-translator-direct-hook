using System.Buffers;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace War3ChatTranslator;

public sealed class War3MemoryChatReader : IDisposable
{
    private readonly record struct MemoryRegion(nint Base, nuint Size);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public nint BaseAddress;
        public nint AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public nuint RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    private const uint ProcessQueryInformation = 0x0400;
    private const uint ProcessVmRead = 0x0010;
    private const uint MemCommit = 0x1000;
    private const uint MemPrivate = 0x20000;
    private const uint PageGuard = 0x100;
    private const uint PageNoAccess = 0x01;
    private const uint PageReadWrite = 0x04;
    private const uint ReadableProtectMask = 0xEE; // READONLY | READWRITE | WRITECOPY | EXECUTE_READ | EXECUTE_READWRITE | EXECUTE_WRITECOPY
    private const int ChunkSize = 1024 * 1024;
    private const int OverlapBytes = 2048;
    private const int WindowSize = 1024;
    private const int MaxJsonObjectBytes = 2048;
    private const nuint MaxSmallRwRegionSize = 2 * 1024 * 1024;
    private const int SmallRwSweepSlices = 5;

    private static readonly TimeSpan ActiveRediscoveryInterval = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EmptyRediscoveryInterval = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan SmallRwRefreshInterval = TimeSpan.FromSeconds(2);

    private static readonly Regex ChatLineRegex = new(
        @"\[(?<channel>All|Allies|Team|Observers|Private)[^\]]*\]\s*\|cff(?<color>[0-9a-fA-F]{6})(?<player>[^:\r\n\0|]{1,64}):\s*\|r(?<message>[^\r\n\0]{1,300})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex InlineColorRegex = new(
        @"\|c[0-9a-fA-F]{8}|\|r",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly List<MemoryRegion> _chatRegions = [];
    private readonly HashSet<MemoryRegion> _chatRegionSet = [];
    private readonly List<MemoryRegion> _smallRwRegions = [];
    private readonly byte[] _buffer = new byte[OverlapBytes + ChunkSize];
    private nint _process;
    private int _pid;
    private int _smallRwSweepIndex;
    private DateTime _lastDiscoveryUtc;
    private DateTime _lastSmallRwRefreshUtc;

    public bool IsAttached => _process != nint.Zero;
    public int ProcessId => _pid;

    public IReadOnlyList<MemoryChatLine> ReadCurrentLines()
    {
        EnsureAttached();
        if (_process == nint.Zero) return [];

        var result = new Dictionary<string, MemoryChatLine>(StringComparer.Ordinal);
        var now = DateTime.UtcNow;
        var rediscoveryInterval = _chatRegions.Count == 0 ? EmptyRediscoveryInterval : ActiveRediscoveryInterval;
        if (now - _lastDiscoveryUtc > rediscoveryInterval)
        {
            DiscoverChatRegions(result);
        }
        else
        {
            var snapshot = _chatRegions.ToArray();
            foreach (var region in snapshot)
            {
                if (!ReadRegion(region, result))
                {
                    RemoveChatRegion(region);
                }
            }

            // Quét xoay vòng các vùng PAGE_READWRITE <= 2 MB để bắt chat phòng host (lobby) phát sinh trên heap mới trong ~1.5s.
            SweepSmallRwRegionsSlice(now, result);
        }

        return [.. result.Values];
    }

    private void EnsureAttached()
    {
        if (_process != nint.Zero)
        {
            try
            {
                using var current = Process.GetProcessById(_pid);
                if (!current.HasExited) return;
            }
            catch
            {
                // Process no longer exists.
            }

            Close();
        }

        var process = Process.GetProcessesByName("Warcraft III").FirstOrDefault();
        if (process is null) return;

        using (process)
        {
            _process = OpenProcess(ProcessQueryInformation | ProcessVmRead, false, process.Id);
            if (_process == nint.Zero)
            {
                throw new InvalidOperationException("Không thể đọc tiến trình Warcraft III.");
            }

            _pid = process.Id;
            _chatRegions.Clear();
            _chatRegionSet.Clear();
            _smallRwRegions.Clear();
            _smallRwSweepIndex = 0;
            _lastDiscoveryUtc = DateTime.MinValue;
            _lastSmallRwRefreshUtc = DateTime.MinValue;
        }
    }

    private void DiscoverChatRegions(Dictionary<string, MemoryChatLine> result)
    {
        var now = DateTime.UtcNow;
        _lastDiscoveryUtc = now;
        _lastSmallRwRefreshUtc = now;
        _chatRegions.Clear();
        _chatRegionSet.Clear();
        _smallRwRegions.Clear();
        _smallRwSweepIndex = 0;

        nuint address = 0;
        var mbiSize = (nuint)Marshal.SizeOf<MemoryBasicInformation>();

        while (VirtualQueryEx(_process, (nint)address, out var info, mbiSize) == mbiSize)
        {
            var baseAddress = (nuint)info.BaseAddress;
            var regionSize = info.RegionSize;

            if (info.State == MemCommit &&
                info.Type == MemPrivate &&
                IsReadable(info.Protect) &&
                regionSize != 0)
            {
                var region = new MemoryRegion((nint)baseAddress, regionSize);
                if (info.Protect == PageReadWrite && regionSize <= MaxSmallRwRegionSize)
                {
                    _smallRwRegions.Add(region);
                }

                if (ScanAndParseRegion(region, result))
                {
                    AddChatRegion(region);
                }
            }

            var next = baseAddress + regionSize;
            if (next <= address) break;
            address = next;
        }
    }

    private void SweepSmallRwRegionsSlice(DateTime now, Dictionary<string, MemoryChatLine> result)
    {
        if (now - _lastSmallRwRefreshUtc > SmallRwRefreshInterval || _smallRwRegions.Count == 0)
        {
            RefreshSmallRwRegionList(now);
        }

        if (_smallRwRegions.Count == 0) return;

        var sliceCount = Math.Max(1, (_smallRwRegions.Count + SmallRwSweepSlices - 1) / SmallRwSweepSlices);
        var scanned = 0;
        while (scanned < sliceCount && _smallRwRegions.Count > 0)
        {
            if (_smallRwSweepIndex >= _smallRwRegions.Count)
            {
                _smallRwSweepIndex = 0;
            }

            var region = _smallRwRegions[_smallRwSweepIndex];
            _smallRwSweepIndex++;
            scanned++;

            if (_chatRegionSet.Contains(region)) continue;

            if (ScanAndParseRegion(region, result))
            {
                AddChatRegion(region);
            }
        }
    }

    private void RefreshSmallRwRegionList(DateTime now)
    {
        _lastSmallRwRefreshUtc = now;
        _smallRwRegions.Clear();

        nuint address = 0;
        var mbiSize = (nuint)Marshal.SizeOf<MemoryBasicInformation>();

        while (VirtualQueryEx(_process, (nint)address, out var info, mbiSize) == mbiSize)
        {
            var baseAddress = (nuint)info.BaseAddress;
            var regionSize = info.RegionSize;

            if (info.State == MemCommit &&
                info.Type == MemPrivate &&
                info.Protect == PageReadWrite &&
                regionSize != 0 &&
                regionSize <= MaxSmallRwRegionSize)
            {
                _smallRwRegions.Add(new MemoryRegion((nint)baseAddress, regionSize));
            }

            var next = baseAddress + regionSize;
            if (next <= address) break;
            address = next;
        }

        if (_smallRwSweepIndex >= _smallRwRegions.Count)
        {
            _smallRwSweepIndex = 0;
        }
    }

    private void AddChatRegion(MemoryRegion region)
    {
        if (_chatRegionSet.Add(region))
        {
            _chatRegions.Add(region);
        }
    }

    private void RemoveChatRegion(MemoryRegion region)
    {
        if (_chatRegionSet.Remove(region))
        {
            _chatRegions.Remove(region);
        }
    }

    private bool ScanAndParseRegion(MemoryRegion region, Dictionary<string, MemoryChatLine> result)
    {
        var found = false;
        ScanRegionBlocks(region, span =>
        {
            if (ContainsChatMarker(span))
            {
                found = true;
                ParseChatLinesInto(span, result);
            }
            return true;
        });
        return found;
    }

    private bool ReadRegion(MemoryRegion region, Dictionary<string, MemoryChatLine> result)
    {
        return ScanRegionBlocks(region, span =>
        {
            ParseChatLinesInto(span, result);
            return true;
        });
    }

    private delegate bool BlockVisitor(ReadOnlySpan<byte> span);

    private bool ScanRegionBlocks(MemoryRegion region, BlockVisitor onBlock)
    {
        nuint offset = 0;
        var overlapLen = 0;
        var anyRead = false;

        while (offset < region.Size)
        {
            var toRead = (int)Math.Min(ChunkSize, region.Size - offset);
            if (!ReadProcessMemory(
                    _process,
                    region.Base + (nint)offset,
                    _buffer.AsSpan(overlapLen, toRead),
                    out var read) || read == 0)
            {
                overlapLen = 0;
                offset += ChunkSize;
                continue;
            }

            anyRead = true;
            var totalLen = overlapLen + (int)read;
            var validSpan = _buffer.AsSpan(0, totalLen);

            if (!onBlock(validSpan))
            {
                return true;
            }

            overlapLen = Math.Min(OverlapBytes, totalLen);
            validSpan.Slice(totalLen - overlapLen, overlapLen).CopyTo(_buffer);
            offset += ChunkSize;
        }

        return anyRead;
    }

    public static bool ContainsChatMarker(ReadOnlySpan<byte> span)
        => ContainsClassicChatMarker(span) || ContainsLobbyJsonMarker(span);

    private static bool ContainsClassicChatMarker(ReadOnlySpan<byte> span)
    {
        if (span.IndexOf("|cff"u8) < 0) return false;
        return span.IndexOf("[All"u8) >= 0 ||
               span.IndexOf("[Team"u8) >= 0 ||
               span.IndexOf("[Observers"u8) >= 0 ||
               span.IndexOf("[Private"u8) >= 0;
    }

    private static bool ContainsLobbyJsonMarker(ReadOnlySpan<byte> span)
    {
        var hasMessageType = span.IndexOf("\"type\":\"message\""u8) >= 0 ||
                             span.IndexOf("\"type\": \"message\""u8) >= 0;
        if (!hasMessageType) return false;

        return span.IndexOf("\"gameChat\""u8) >= 0 ||
               span.IndexOf("\"lan\""u8) >= 0 ||
               span.IndexOf("\"party\""u8) >= 0 ||
               span.IndexOf("\"whisper\""u8) >= 0;
    }

    public static IReadOnlyList<MemoryChatLine> ParseChatLines(ReadOnlySpan<byte> span)
    {
        var result = new Dictionary<string, MemoryChatLine>(StringComparer.Ordinal);
        ParseChatLinesInto(span, result);
        return [.. result.Values];
    }

    internal static void ParseChatLinesInto(ReadOnlySpan<byte> span, Dictionary<string, MemoryChatLine> result)
    {
        if (ContainsClassicChatMarker(span))
        {
            ParseClassicChatLinesInto(span, result);
        }

        if (ContainsLobbyJsonMarker(span))
        {
            ParseLobbyJsonLinesInto(span, result);
        }
    }

    private static void ParseClassicChatLinesInto(ReadOnlySpan<byte> span, Dictionary<string, MemoryChatLine> result)
    {
        // Chỉ decode các cửa sổ nhỏ quanh prefix kênh chat thay vì decode cả khối 1 MB.
        var pos = 0;
        while (pos < span.Length)
        {
            var nextBracket = span[pos..].IndexOf((byte)'[');
            if (nextBracket < 0) break;

            var start = pos + nextBracket;
            var tail = span[start..];
            if (!StartsWithChannelPrefix(tail))
            {
                pos = start + 1;
                continue;
            }

            var end = Math.Min(span.Length, start + WindowSize);
            // Gộp các tin nhắn nằm sát nhau vào cùng một lần decode để tránh tách đôi giữa chừng.
            while (end < span.Length)
            {
                var lookAheadStart = Math.Max(start + 1, end - OverlapBytes);
                var nextInTail = span[lookAheadStart..end].IndexOf((byte)'[');
                if (nextInTail < 0) break;

                var candidate = lookAheadStart + nextInTail;
                if (!StartsWithChannelPrefix(span[candidate..])) break;

                var extended = Math.Min(span.Length, candidate + WindowSize);
                if (extended <= end) break;
                end = extended;
            }

            var text = Encoding.UTF8.GetString(span[start..end]);
            foreach (Match match in ChatLineRegex.Matches(text))
            {
                var player = Clean(match.Groups["player"].Value);
                var message = Clean(InlineColorRegex.Replace(match.Groups["message"].Value, ""));
                if (player.Length == 0 || message.Length == 0) continue;

                var key = player + "\n" + message;
                result[key] = new MemoryChatLine(player, message, "#" + match.Groups["color"].Value);
            }

            pos = end;
        }
    }

    private static void ParseLobbyJsonLinesInto(ReadOnlySpan<byte> span, Dictionary<string, MemoryChatLine> result)
    {
        var pos = 0;
        while (pos < span.Length)
        {
            var rel = FindNextMessageTypeMarker(span[pos..], out var markerLen);
            if (rel < 0) break;

            var markerIdx = pos + rel;
            if (TryExtractLobbyMessageAround(span, markerIdx, out var objEnd, out var line))
            {
                var key = line.Player + "\n" + line.Message;
                result[key] = line;
                pos = Math.Max(markerIdx + markerLen, objEnd + 1);
            }
            else
            {
                pos = markerIdx + markerLen;
            }
        }
    }

    private static int FindNextMessageTypeMarker(ReadOnlySpan<byte> slice, out int markerLength)
    {
        var compactIdx = slice.IndexOf("\"type\":\"message\""u8);
        var spacedIdx = slice.IndexOf("\"type\": \"message\""u8);

        if (compactIdx >= 0 && (spacedIdx < 0 || compactIdx <= spacedIdx))
        {
            markerLength = "\"type\":\"message\""u8.Length;
            return compactIdx;
        }

        if (spacedIdx >= 0)
        {
            markerLength = "\"type\": \"message\""u8.Length;
            return spacedIdx;
        }

        markerLength = 0;
        return -1;
    }

    private static bool TryExtractLobbyMessageAround(
        ReadOnlySpan<byte> span,
        int markerIdx,
        out int objEnd,
        out MemoryChatLine line)
    {
        objEnd = -1;
        line = default!;

        var minStart = Math.Max(0, markerIdx - 1024);
        var lastNull = span[minStart..markerIdx].LastIndexOf((byte)0);
        if (lastNull >= 0)
        {
            minStart += lastNull + 1;
        }

        // Ưu tiên mốc "message":{ vì đây là gói JSON chuẩn giữa Warcraft III.exe và BlizzardBrowser.
        var wrappedRel = span[minStart..markerIdx].LastIndexOf("\"message\":{"u8);
        if (wrappedRel >= 0)
        {
            var braceStart = minStart + wrappedRel + "\"message\":"u8.Length;
            if (TryFindBalancedJsonEnd(span, braceStart, out objEnd) &&
                objEnd > markerIdx &&
                TryReadLobbyMessage(span[braceStart..(objEnd + 1)], out line))
            {
                return true;
            }
        }

        var wrappedSpacedRel = span[minStart..markerIdx].LastIndexOf("\"message\": {"u8);
        if (wrappedSpacedRel >= 0)
        {
            var braceStart = minStart + wrappedSpacedRel + "\"message\": "u8.Length;
            if (TryFindBalancedJsonEnd(span, braceStart, out objEnd) &&
                objEnd > markerIdx &&
                TryReadLobbyMessage(span[braceStart..(objEnd + 1)], out line))
            {
                return true;
            }
        }

        // Fallback: thử từ '{' ngoài cùng hợp lệ gần marker nhất (bỏ qua '{' lồng bên trong content).
        for (var i = minStart; i < markerIdx; i++)
        {
            if (span[i] != (byte)'{') continue;
            if (!LooksLikeJsonObjectStart(span, i + 1)) continue;

            if (TryFindBalancedJsonEnd(span, i, out objEnd) &&
                objEnd > markerIdx &&
                TryReadLobbyMessage(span[i..(objEnd + 1)], out line))
            {
                return true;
            }
        }

        return false;
    }

    private static bool LooksLikeJsonObjectStart(ReadOnlySpan<byte> span, int indexAfterBrace)
    {
        var limit = Math.Min(span.Length, indexAfterBrace + 16);
        for (var i = indexAfterBrace; i < limit; i++)
        {
            var b = span[i];
            if (b is (byte)' ' or (byte)'\t' or (byte)'\r' or (byte)'\n') continue;
            return b == (byte)'"';
        }
        return false;
    }

    private static bool TryFindBalancedJsonEnd(ReadOnlySpan<byte> span, int braceStart, out int braceEnd)
    {
        braceEnd = -1;
        if ((uint)braceStart >= (uint)span.Length || span[braceStart] != (byte)'{') return false;

        var limit = Math.Min(span.Length, braceStart + MaxJsonObjectBytes);
        var depth = 0;
        var inString = false;
        var escaped = false;

        for (var i = braceStart; i < limit; i++)
        {
            var b = span[i];
            if (b == 0) return false;

            if (inString)
            {
                if (escaped)
                {
                    escaped = false;
                }
                else if (b == (byte)'\\')
                {
                    escaped = true;
                }
                else if (b == (byte)'"')
                {
                    inString = false;
                }
                continue;
            }

            if (b == (byte)'"')
            {
                inString = true;
            }
            else if (b == (byte)'{')
            {
                depth++;
            }
            else if (b == (byte)'}')
            {
                depth--;
                if (depth == 0)
                {
                    braceEnd = i;
                    return true;
                }
                if (depth < 0) return false;
            }
        }

        return false;
    }

    private static bool TryReadLobbyMessage(ReadOnlySpan<byte> jsonSpan, out MemoryChatLine line)
    {
        line = default!;
        try
        {
            var reader = new Utf8JsonReader(jsonSpan);
            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return false;

            string? type = null;
            string? source = null;
            string? sender = null;
            string? content = null;

            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.EndObject) break;
                if (reader.TokenType != JsonTokenType.PropertyName) continue;

                var prop = reader.GetString();
                if (!reader.Read()) break;

                if (reader.TokenType == JsonTokenType.String)
                {
                    var val = reader.GetString();
                    switch (prop)
                    {
                        case "type": type = val; break;
                        case "source": source = val; break;
                        case "sender": sender = val; break;
                        case "content": content = val; break;
                    }
                }
                else if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray)
                {
                    reader.Skip();
                }
            }

            if (!string.Equals(type, "message", StringComparison.OrdinalIgnoreCase)) return false;
            if (!TryGetLobbySourceColor(source, out var colorHex)) return false;

            var player = Clean(sender ?? "");
            var message = Clean(InlineColorRegex.Replace(content ?? "", ""));
            if (player.Length == 0 || message.Length == 0) return false;

            line = new MemoryChatLine(player, message, colorHex);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryGetLobbySourceColor(string? source, out string colorHex)
    {
        if (string.Equals(source, "gameChat", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(source, "lan", StringComparison.OrdinalIgnoreCase))
        {
            colorHex = "#FFB266";
            return true;
        }

        if (string.Equals(source, "party", StringComparison.OrdinalIgnoreCase))
        {
            colorHex = "#7FEAFF";
            return true;
        }

        if (string.Equals(source, "whisper", StringComparison.OrdinalIgnoreCase))
        {
            colorHex = "#FF7FEA";
            return true;
        }

        colorHex = "";
        return false;
    }

    private static bool StartsWithChannelPrefix(ReadOnlySpan<byte> slice) =>
        slice.StartsWith("[All]"u8) ||
        slice.StartsWith("[Allies]"u8) ||
        slice.StartsWith("[Team]"u8) ||
        slice.StartsWith("[Observers]"u8) ||
        slice.StartsWith("[Private]"u8) ||
        slice.StartsWith("[All "u8) ||
        slice.StartsWith("[Allies "u8) ||
        slice.StartsWith("[Team "u8) ||
        slice.StartsWith("[Observers "u8) ||
        slice.StartsWith("[Private "u8);

    private static bool IsReadable(uint protect) =>
        (protect & (PageGuard | PageNoAccess)) == 0 && (protect & ReadableProtectMask) != 0;

    private static string Clean(string value) =>
        string.Join(' ', value.Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();

    private void Close()
    {
        if (_process != nint.Zero)
        {
            CloseHandle(_process);
        }
        _process = nint.Zero;
        _pid = 0;
        _chatRegions.Clear();
        _chatRegionSet.Clear();
        _smallRwRegions.Clear();
        _smallRwSweepIndex = 0;
    }

    public void Dispose() => Close();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern nint OpenProcess(uint access, bool inherit, int processId);

    private static bool ReadProcessMemory(nint process, nint address, Span<byte> buffer, out nuint read)
    {
        unsafe
        {
            fixed (byte* ptr = buffer)
            {
                return ReadProcessMemoryNative(process, address, ptr, buffer.Length, out read);
            }
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "ReadProcessMemory", SetLastError = true)]
    private static extern unsafe bool ReadProcessMemoryNative(
        nint process,
        nint address,
        byte* buffer,
        int size,
        out nuint read);

    [DllImport("kernel32.dll")]
    private static extern nuint VirtualQueryEx(nint process, nint address, out MemoryBasicInformation info, nuint length);

    [DllImport("kernel32.dll")]
    private static extern bool CloseHandle(nint handle);
}
