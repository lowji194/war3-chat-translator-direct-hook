using System.Collections.Concurrent;

namespace War3ChatTranslator;

public sealed class ChatMonitor : IDisposable
{
    private const int MaxSeenHistory = 500;
    private const int MaxRetriesPerMessage = 3;

    private readonly GeminiService _ai;
    private readonly Func<AppSettings> _settings;
    private readonly Func<string> _geminiKey;
    private readonly Func<string> _customKey;
    private readonly HashSet<string> _seen = new(StringComparer.Ordinal);
    private readonly Queue<string> _seenOrder = new();
    private readonly Dictionary<string, int> _failures = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, DateTime> _recentOutgoingEchoes = new(StringComparer.OrdinalIgnoreCase);
    private readonly CancellationTokenSource _stop = new();
    private Task? _loop;
    private string _lastStatus = "";
    private int _baselineProcessId;

    public event Action<TranslatedChatEvent>? TranslationReady;
    public event Action<string>? StatusChanged;

    public ChatMonitor(
        GeminiService ai,
        Func<AppSettings> settings,
        Func<string> geminiKey,
        Func<string> customKey)
    {
        _ai = ai;
        _settings = settings;
        _geminiKey = geminiKey;
        _customKey = customKey;
    }

    public void Start() => _loop ??= Task.Run(() => MonitorLoopAsync(_stop.Token));

    public void RegisterOutgoingEcho(string sentMessage)
    {
        var normalized = NormalizeMessage(sentMessage);
        if (normalized.Length > 0)
        {
            _recentOutgoingEchoes[normalized] = DateTime.UtcNow.AddSeconds(120);
        }
    }

    public static bool IsExcludedPlayer(string? chatPlayer, string? excludedNames)
    {
        if (string.IsNullOrWhiteSpace(chatPlayer) || string.IsNullOrWhiteSpace(excludedNames))
        {
            return false;
        }

        var actual = chatPlayer.Trim();
        var hashIdx = actual.IndexOf('#');
        var actualBase = hashIdx > 0 ? actual[..hashIdx] : actual;

        var entries = excludedNames.Split([',', ';', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var entry in entries)
        {
            if (entry.Length == 0) continue;
            if (string.Equals(actual, entry, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Nếu người dùng nhập tên không kèm #BattleTag, tự khớp cả dạng Name#1234 trong game.
            if (!entry.Contains('#') && string.Equals(actualBase, entry, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private bool ConsumeRecentOutgoingEcho(string message)
    {
        var normalized = NormalizeMessage(message);
        if (normalized.Length == 0) return false;

        if (_recentOutgoingEchoes.TryGetValue(normalized, out var expiresAt))
        {
            if (DateTime.UtcNow <= expiresAt)
            {
                _recentOutgoingEchoes.TryRemove(normalized, out _);
                return true;
            }
            _recentOutgoingEchoes.TryRemove(normalized, out _);
        }
        return false;
    }

    private static string NormalizeMessage(string text)
        => string.Join(' ', (text ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        using var reader = new War3MemoryChatReader();
        var isEn = string.Equals(_settings().UiLanguage, "en", StringComparison.OrdinalIgnoreCase);
        PublishStatus(isEn ? "Connecting to Warcraft III memory…" : "Đang kết nối bộ nhớ Warcraft III…");

        while (!ct.IsCancellationRequested)
        {
            try
            {
                var lines = reader.ReadCurrentLines();
                var cfg = _settings();
                isEn = string.Equals(cfg.UiLanguage, "en", StringComparison.OrdinalIgnoreCase);
                var providerLabel = cfg.PrimaryProvider == AiProviderKind.Gemini ? "Gemini" : "AI Custom";
                PublishStatus(reader.IsAttached
                    ? (isEn ? $"Watching ({providerLabel})" : $"Đang theo dõi ({providerLabel})")
                    : (isEn ? "Waiting for Warcraft III…" : "Đang chờ Warcraft III…"));

                if (reader.IsAttached && _baselineProcessId != reader.ProcessId)
                {
                    ResetSeen(lines);
                    _baselineProcessId = reader.ProcessId;
                    PublishStatus(isEn ? $"Match baseline ready ({providerLabel})." : $"Đã tạo mốc trận đấu ({providerLabel}).");
                    await Task.Delay(300, ct);
                    continue;
                }

                foreach (var line in lines)
                {
                    var key = line.Player + "\n" + line.Message;
                    if (_seen.Contains(key)) continue;

                    cfg = _settings();
                    if (IsExcludedPlayer(line.Player, cfg.ExcludedPlayerNames) ||
                        ConsumeRecentOutgoingEcho(line.Message))
                    {
                        MarkSeen(key);
                        continue;
                    }

                    try
                    {
                        isEn = string.Equals(cfg.UiLanguage, "en", StringComparison.OrdinalIgnoreCase);
                        var targetLang = string.IsNullOrWhiteSpace(cfg.IncomingTargetLanguage)
                            ? "Vietnamese"
                            : cfg.IncomingTargetLanguage.Trim();

                        var res = await _ai.TranslateWithRoutingAsync(
                            cfg.PrimaryProvider,
                            cfg.AutoFallback,
                            _geminiKey(),
                            cfg.GeminiModel,
                            _customKey(),
                            cfg.CustomEndpoint,
                            cfg.CustomModel,
                            line.Message,
                            targetLang,
                            ct);

                        MarkSeen(key);
                        _failures.Remove(key);

                        if (res.UsedFallback)
                        {
                            var fallbackLabel = res.UsedProvider == AiProviderKind.Gemini ? "Gemini" : "AI Custom";
                            PublishStatus(isEn
                                ? $"Primary AI failed → fallback {fallbackLabel}"
                                : $"AI chính lỗi → tự động fallback {fallbackLabel}");
                        }

                        TranslationReady?.Invoke(new TranslatedChatEvent(
                            line.Message,
                            res.Text,
                            line.Player,
                            res.UsedFallback ? "FALLBACK" : "AUTO",
                            line.ColorHex));
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        var count = _failures.GetValueOrDefault(key) + 1;
                        _failures[key] = count;
                        if (count >= MaxRetriesPerMessage)
                        {
                            MarkSeen(key);
                            _failures.Remove(key);
                        }
                        WriteDiagnostic(ex);
                        PublishStatus(isEn
                            ? $"Translate error ({ex.GetType().Name}): {ex.Message}"
                            : $"Lỗi dịch chat ({ex.GetType().Name}): {ex.Message}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                WriteDiagnostic(ex);
                PublishStatus(isEn
                    ? $"Memory error ({ex.GetType().Name}): {ex.Message}"
                    : $"Lỗi đọc bộ nhớ ({ex.GetType().Name}): {ex.Message}");
            }

            await Task.Delay(300, ct);
        }
    }

    private void ResetSeen(IReadOnlyList<MemoryChatLine> baselineLines)
    {
        _seen.Clear();
        _seenOrder.Clear();
        _failures.Clear();
        foreach (var line in baselineLines)
        {
            MarkSeen(line.Player + "\n" + line.Message);
        }
    }

    private void MarkSeen(string key)
    {
        if (_seen.Add(key))
        {
            _seenOrder.Enqueue(key);
            while (_seen.Count > MaxSeenHistory && _seenOrder.TryDequeue(out var oldest))
            {
                _seen.Remove(oldest);
            }
        }
    }

    private void PublishStatus(string value)
    {
        if (!string.Equals(_lastStatus, value, StringComparison.Ordinal))
        {
            _lastStatus = value;
            StatusChanged?.Invoke(value);
        }
    }

    private static void WriteDiagnostic(Exception ex)
    {
        try
        {
            var folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "War3ChatTranslator");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, "diagnostic.log"), $"[{DateTime.Now:O}] {ex}\r\n");
        }
        catch
        {
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try { _loop?.Wait(TimeSpan.FromSeconds(1)); }
        catch { }
        _stop.Dispose();
    }
}
