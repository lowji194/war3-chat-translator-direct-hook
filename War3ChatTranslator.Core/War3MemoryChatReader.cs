using System.Buffers;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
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
    private const uint ReadableProtectMask = 0xEE; // READONLY | READWRITE | WRITECOPY | EXECUTE_READ | EXECUTE_READWRITE | EXECUTE_WRITECOPY
    private const int ChunkSize = 1024 * 1024;
    private const int OverlapBytes = 512;
    private const int WindowSize = 1024;

    private static readonly TimeSpan ActiveRediscoveryInterval = TimeSpan.FromSeconds(180);
    private static readonly TimeSpan EmptyRediscoveryInterval = TimeSpan.FromSeconds(3);

    private static readonly Regex ChatLineRegex = new(
        @"\[(?<channel>All|Allies|Team|Observers|Private)[^\]]*\]\s*\|cff(?<color>[0-9a-fA-F]{6})(?<player>[^:\r\n\0|]{1,64}):\s*\|r(?<message>[^\r\n\0]{1,300})",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex InlineColorRegex = new(
        @"\|c[0-9a-fA-F]{8}|\|r",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly List<MemoryRegion> _chatRegions = [];
    private readonly byte[] _buffer = new byte[OverlapBytes + ChunkSize];
    private nint _process;
    private int _pid;
    private DateTime _lastDiscoveryUtc;

    public bool IsAttached => _process != nint.Zero;
    public int ProcessId => _pid;

    public IReadOnlyList<MemoryChatLine> ReadCurrentLines()
    {
        EnsureAttached();
        if (_process == nint.Zero) return [];

        var rediscoveryInterval = _chatRegions.Count == 0 ? EmptyRediscoveryInterval : ActiveRediscoveryInterval;
        if (DateTime.UtcNow - _lastDiscoveryUtc > rediscoveryInterval)
        {
            DiscoverChatRegions();
        }

        var result = new Dictionary<string, MemoryChatLine>(StringComparer.Ordinal);
        var snapshot = _chatRegions.ToArray();
        foreach (var region in snapshot)
        {
            if (!ReadRegion(region, result))
            {
                _chatRegions.Remove(region);
            }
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
            _lastDiscoveryUtc = DateTime.MinValue;
        }
    }

    private void DiscoverChatRegions()
    {
        _lastDiscoveryUtc = DateTime.UtcNow;
        _chatRegions.Clear();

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
                if (RegionContainsChatMarker(region))
                {
                    _chatRegions.Add(region);
                }
            }

            var next = baseAddress + regionSize;
            if (next <= address) break;
            address = next;
        }
    }

    private bool RegionContainsChatMarker(MemoryRegion region)
    {
        var found = false;
        ScanRegionBlocks(region, span =>
        {
            if (ContainsChatMarker(span))
            {
                found = true;
                return false; // Dừng quét sớm ngay khi thấy marker.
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
    {
        if (span.IndexOf("|cff"u8) < 0) return false;
        return span.IndexOf("[All"u8) >= 0 ||
               span.IndexOf("[Team"u8) >= 0 ||
               span.IndexOf("[Observers"u8) >= 0 ||
               span.IndexOf("[Private"u8) >= 0;
    }

    public static IReadOnlyList<MemoryChatLine> ParseChatLines(ReadOnlySpan<byte> span)
    {
        var result = new Dictionary<string, MemoryChatLine>(StringComparer.Ordinal);
        ParseChatLinesInto(span, result);
        return [.. result.Values];
    }

    internal static void ParseChatLinesInto(ReadOnlySpan<byte> span, Dictionary<string, MemoryChatLine> result)
    {
        if (!ContainsChatMarker(span)) return;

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
        string.Join(' ', value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)).Trim();

    private void Close()
    {
        if (_process != nint.Zero)
        {
            CloseHandle(_process);
        }
        _process = nint.Zero;
        _pid = 0;
        _chatRegions.Clear();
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
