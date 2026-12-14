using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace War3ChatTranslator;

public sealed record TranslationResult(string Text, AiProviderKind UsedProvider, bool UsedFallback);

public sealed class GeminiService
{
    private const int MaxCacheEntries = 500;

    private readonly HttpClient _http;
    private readonly ConcurrentDictionary<string, string> _cache = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _cacheOrder = new();

    public GeminiService(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
    }

    public Task<string> TranslateAsync(
        string apiKey,
        string model,
        string text,
        string targetLanguage,
        CancellationToken ct = default)
        => TranslateWithGeminiAsync(apiKey, model, text, targetLanguage, ct);

    public async Task<IReadOnlyList<string>> FetchGeminiModelsAsync(string apiKey, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return [];

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "https://generativelanguage.googleapis.com/v1beta/models?pageSize=100");
        request.Headers.Add("x-goog-api-key", apiKey.Trim());

        using var response = await _http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(ParseApiError(json), null, response.StatusCode);
        }

        return ParseGeminiModels(json);
    }

    public async Task<IReadOnlyList<string>> FetchCustomModelsAsync(
        string endpoint,
        string apiKey,
        CancellationToken ct = default)
    {
        var modelsUri = BuildCustomModelsUri(endpoint);
        if (modelsUri is null) return [];

        using var request = new HttpRequestMessage(HttpMethod.Get, modelsUri);
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        }

        using var response = await _http.SendAsync(request, ct);
        var json = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(ParseApiError(json), null, response.StatusCode);
        }

        return ParseOpenAiModels(json);
    }

    public static Uri? BuildCustomModelsUri(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)) return null;
        if (!Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return null;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        string modelsPath;
        if (path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase))
        {
            modelsPath = path[..^"/chat/completions".Length] + "/models";
        }
        else if (path.EndsWith("/completions", StringComparison.OrdinalIgnoreCase))
        {
            modelsPath = path[..^"/completions".Length] + "/models";
        }
        else if (path.EndsWith("/responses", StringComparison.OrdinalIgnoreCase))
        {
            modelsPath = path[..^"/responses".Length] + "/models";
        }
        else if (path.EndsWith("/models", StringComparison.OrdinalIgnoreCase))
        {
            modelsPath = path;
        }
        else if (path.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            modelsPath = path + "/models";
        }
        else
        {
            modelsPath = (path.Length == 0 ? "" : path) + "/v1/models";
        }

        var builder = new UriBuilder(uri)
        {
            Path = modelsPath,
            Query = ""
        };
        return builder.Uri;
    }

    public static IReadOnlyList<string> ParseGeminiModels(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("models", out var models) ||
            models.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in models.EnumerateArray())
        {
            if (!item.TryGetProperty("name", out var nameProp)) continue;
            var rawName = nameProp.GetString();
            if (string.IsNullOrWhiteSpace(rawName)) continue;

            if (item.TryGetProperty("supportedGenerationMethods", out var methods) &&
                methods.ValueKind == JsonValueKind.Array)
            {
                var supportsGenerate = false;
                foreach (var m in methods.EnumerateArray())
                {
                    if (string.Equals(m.GetString(), "generateContent", StringComparison.OrdinalIgnoreCase))
                    {
                        supportsGenerate = true;
                        break;
                    }
                }
                if (!supportsGenerate) continue;
            }

            var clean = rawName.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
                ? rawName["models/".Length..]
                : rawName;

            if (clean.Contains("gemini", StringComparison.OrdinalIgnoreCase) && seen.Add(clean))
            {
                result.Add(clean);
            }
        }

        return result;
    }

    public static IReadOnlyList<string> ParseOpenAiModels(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        JsonElement listElement;

        if (root.ValueKind == JsonValueKind.Array)
        {
            listElement = root;
        }
        else if (root.TryGetProperty("data", out var dataProp) && dataProp.ValueKind == JsonValueKind.Array)
        {
            listElement = dataProp;
        }
        else if (root.TryGetProperty("models", out var modelsProp) && modelsProp.ValueKind == JsonValueKind.Array)
        {
            listElement = modelsProp;
        }
        else
        {
            return [];
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in listElement.EnumerateArray())
        {
            string? id = item.ValueKind switch
            {
                JsonValueKind.String => item.GetString(),
                JsonValueKind.Object when item.TryGetProperty("id", out var idProp) => idProp.GetString(),
                JsonValueKind.Object when item.TryGetProperty("name", out var nameProp) => nameProp.GetString(),
                _ => null
            };
            if (!string.IsNullOrWhiteSpace(id) && seen.Add(id.Trim()))
            {
                result.Add(id.Trim());
            }
        }

        return result;
    }

    public async Task<TranslationResult> TranslateWithRoutingAsync(
        AiProviderKind primaryProvider,
        bool autoFallback,
        string geminiApiKey,
        string geminiModel,
        string customApiKey,
        string customEndpoint,
        string customModel,
        string text,
        string targetLanguage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new TranslationResult("", primaryProvider, false);
        }

        var trimmed = text.Trim();
        if (ShouldPassThroughWithoutApi(trimmed))
        {
            return new TranslationResult(trimmed, primaryProvider, false);
        }

        var normalizedLanguage = string.IsNullOrWhiteSpace(targetLanguage) ? "Vietnamese" : targetLanguage.Trim();
        var secondaryProvider = primaryProvider == AiProviderKind.Gemini
            ? AiProviderKind.Custom
            : AiProviderKind.Gemini;

        try
        {
            var primaryText = await TranslateByProviderAsync(
                primaryProvider,
                geminiApiKey,
                geminiModel,
                customApiKey,
                customEndpoint,
                customModel,
                trimmed,
                normalizedLanguage,
                ct);
            return new TranslationResult(primaryText, primaryProvider, false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception primaryEx) when (autoFallback)
        {
            try
            {
                var fallbackText = await TranslateByProviderAsync(
                    secondaryProvider,
                    geminiApiKey,
                    geminiModel,
                    customApiKey,
                    customEndpoint,
                    customModel,
                    trimmed,
                    normalizedLanguage,
                    ct);
                return new TranslationResult(fallbackText, secondaryProvider, true);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception fallbackEx)
            {
                throw new InvalidOperationException(
                    $"{ProviderName(primaryProvider)} error ({primaryEx.Message}); fallback {ProviderName(secondaryProvider)} failed ({fallbackEx.Message}).",
                    fallbackEx);
            }
        }
    }

    private Task<string> TranslateByProviderAsync(
        AiProviderKind provider,
        string geminiApiKey,
        string geminiModel,
        string customApiKey,
        string customEndpoint,
        string customModel,
        string text,
        string targetLanguage,
        CancellationToken ct)
    {
        return provider == AiProviderKind.Gemini
            ? TranslateWithGeminiAsync(geminiApiKey, geminiModel, text, targetLanguage, ct)
            : TranslateWithCustomAiAsync(customApiKey, customEndpoint, customModel, text, targetLanguage, ct);
    }

    private static string ProviderName(AiProviderKind provider)
        => provider == AiProviderKind.Gemini ? "Gemini" : "AI Custom";

    public async Task<string> TranslateWithGeminiAsync(
        string apiKey,
        string model,
        string text,
        string targetLanguage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var trimmed = text.Trim();
        if (ShouldPassThroughWithoutApi(trimmed)) return trimmed;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Gemini API key is not configured.");
        }

        var chosenModel = string.IsNullOrWhiteSpace(model) ? "gemini-3.5-flash-lite" : model.Trim();
        var cacheKey = $"gemini\n{chosenModel}\n{targetLanguage}\n{trimmed}";
        if (_cache.TryGetValue(cacheKey, out var cached)) return cached;

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var prompt = BuildTranslationPrompt(trimmed, targetLanguage);
            var body = new
            {
                contents = new[] { new { role = "user", parts = new[] { new { text = prompt } } } },
                generationConfig = new { temperature = 0.1, maxOutputTokens = 256 }
            };

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                $"https://generativelanguage.googleapis.com/v1beta/models/{Uri.EscapeDataString(chosenModel)}:generateContent");
            request.Headers.Add("x-goog-api-key", apiKey);
            request.Content = JsonContent.Create(body);

            using var response = await _http.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(ParseApiError(json), null, response.StatusCode);
            }

            var candidate = ExtractGeminiCandidateText(json);
            var validated = ValidateTranslationResult(trimmed, candidate);
            if (validated is not null)
            {
                CacheResult(cacheKey, validated);
                return validated;
            }
        }

        throw new InvalidOperationException("Gemini returned an empty or invalid response.");
    }

    public async Task<string> TranslateWithCustomAiAsync(
        string apiKey,
        string endpoint,
        string model,
        string text,
        string targetLanguage,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var trimmed = text.Trim();
        if (ShouldPassThroughWithoutApi(trimmed)) return trimmed;

        if (string.IsNullOrWhiteSpace(endpoint) ||
            !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("AI Custom endpoint URL is invalid or not configured.");
        }

        var chosenModel = string.IsNullOrWhiteSpace(model) ? "gpt-4o-mini" : model.Trim();
        var cacheKey = $"custom\n{uri}\n{chosenModel}\n{targetLanguage}\n{trimmed}";
        if (_cache.TryGetValue(cacheKey, out var cached)) return cached;

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var prompt = BuildTranslationPrompt(trimmed, targetLanguage);
            var body = new
            {
                model = chosenModel,
                messages = new[]
                {
                    new { role = "system", content = "You are a fast, concise Warcraft III in-game chat translator. Output only the translated text." },
                    new { role = "user", content = prompt }
                },
                temperature = 0.1,
                max_tokens = 256
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, uri);
            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
            }
            request.Content = JsonContent.Create(body);

            using var response = await _http.SendAsync(request, ct);
            var json = await response.Content.ReadAsStringAsync(ct);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException(ParseApiError(json), null, response.StatusCode);
            }

            var candidate = ExtractOpenAiCandidateText(json);
            var validated = ValidateTranslationResult(trimmed, candidate);
            if (validated is not null)
            {
                CacheResult(cacheKey, validated);
                return validated;
            }
        }

        throw new InvalidOperationException("AI Custom returned an empty or invalid response.");
    }

    private static string BuildTranslationPrompt(string text, string targetLanguage) =>
        $"Translate the exact text between <chat> tags into {targetLanguage}. " +
        "Preserve game abbreviations, numbers, and tone. Return only the translated sentence. " +
        "If the text is already natural in the target language or is universal gaming slang (like gg, ok, mid), return it as-is. " +
        $"Never return placeholders such as {{text}} or {{input}}.\n<chat>{text}</chat>";

    public static bool ShouldPassThroughWithoutApi(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        var trimmed = text.Trim();
        if (trimmed.StartsWith('-') || trimmed.StartsWith('/') || trimmed.StartsWith('!'))
        {
            return true;
        }

        foreach (var ch in trimmed)
        {
            if (char.IsLetter(ch)) return false;
        }

        return true;
    }

    public static string? ValidateTranslationResult(string originalText, string? candidateText)
    {
        if (string.IsNullOrWhiteSpace(candidateText)) return null;

        var cleaned = candidateText.Trim().Trim('"').Trim();
        if (cleaned.Length == 0) return null;

        var compact = cleaned.Replace(" ", "").ToLowerInvariant();
        var originalCompact = originalText.Trim().Replace(" ", "").ToLowerInvariant();

        if ((compact is "{text}" or "{input}" or "text" or "input") && compact != originalCompact)
        {
            return null;
        }

        return cleaned;
    }

    private void CacheResult(string key, string value)
    {
        if (_cache.TryAdd(key, value))
        {
            _cacheOrder.Enqueue(key);
            while (_cache.Count > MaxCacheEntries && _cacheOrder.TryDequeue(out var oldest))
            {
                _cache.TryRemove(oldest, out _);
            }
        }
    }

    private static string? ExtractGeminiCandidateText(string json)
    {
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var first = candidates[0];
        if (!first.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array ||
            parts.GetArrayLength() == 0)
        {
            return null;
        }

        return parts[0].TryGetProperty("text", out var textProp) ? textProp.GetString() : null;
    }

    private static string? ExtractOpenAiCandidateText(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("choices", out var choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0)
        {
            var first = choices[0];
            if (first.TryGetProperty("message", out var msg) &&
                msg.TryGetProperty("content", out var content) &&
                content.ValueKind == JsonValueKind.String)
            {
                return content.GetString();
            }
            if (first.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
            {
                return textProp.GetString();
            }
        }

        if (root.TryGetProperty("output_text", out var outputText) && outputText.ValueKind == JsonValueKind.String)
        {
            return outputText.GetString();
        }

        return null;
    }

    private static string ParseApiError(string json)
    {
        try
        {
            var root = JsonDocument.Parse(json).RootElement;
            if (root.TryGetProperty("error", out var err))
            {
                if (err.ValueKind == JsonValueKind.String) return err.GetString() ?? "AI API error";
                if (err.TryGetProperty("message", out var msg)) return msg.GetString() ?? "AI API error";
            }
            if (root.TryGetProperty("message", out var topMsg)) return topMsg.GetString() ?? "AI API error";
            return "AI API error";
        }
        catch
        {
            return "AI API error";
        }
    }
}
