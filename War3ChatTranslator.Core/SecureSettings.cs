using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace War3ChatTranslator;

public enum AiProviderKind
{
    Gemini,
    Custom
}

public enum OverlayDisplayMode
{
    FrameAndText,
    TextOnly
}

public sealed class AppSettings
{
    public string UiLanguage { get; set; } = "vi";
    public AiProviderKind PrimaryProvider { get; set; } = AiProviderKind.Gemini;
    public bool AutoFallback { get; set; } = true;
    public string GeminiModel { get; set; } = "gemini-3.5-flash-lite";
    public string CustomEndpoint { get; set; } = "";
    public string CustomModel { get; set; } = "gpt-4o-mini";
    public string IncomingTargetLanguage { get; set; } = "Vietnamese";
    public string OutgoingTargetLanguage { get; set; } = "English";
    public string ExcludedPlayerNames { get; set; } = "";
    public OverlayDisplayMode OverlayMode { get; set; } = OverlayDisplayMode.FrameAndText;
    public bool OverlayEnabled { get; set; } = true;
    public bool IsPinnedToCorner { get; set; }
}

public static class SecureSettings
{
    private static readonly string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "War3ChatTranslator");

    private static readonly string GeminiKeyFile = Path.Combine(Folder, "gemini-key.bin");
    private static readonly string CustomKeyFile = Path.Combine(Folder, "custom-ai-key.bin");
    private static readonly string SettingsFile = Path.Combine(Folder, "settings.json");

    private static readonly byte[] GeminiEntropy = Encoding.UTF8.GetBytes("War3ChatTranslator.Gemini.v1");
    private static readonly byte[] CustomEntropy = Encoding.UTF8.GetBytes("War3ChatTranslator.CustomAi.v1");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void SaveApiKey(string apiKey) => SaveSecret(GeminiKeyFile, GeminiEntropy, apiKey);
    public static string LoadApiKey() => LoadSecret(GeminiKeyFile, GeminiEntropy);

    public static void SaveCustomApiKey(string apiKey) => SaveSecret(CustomKeyFile, CustomEntropy, apiKey);
    public static string LoadCustomApiKey() => LoadSecret(CustomKeyFile, CustomEntropy);

    public static void SaveAppSettings(AppSettings settings)
    {
        Directory.CreateDirectory(Folder);
        File.WriteAllText(SettingsFile, JsonSerializer.Serialize(settings, JsonOptions));
    }

    public static AppSettings LoadAppSettings()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return new AppSettings();
            var json = File.ReadAllText(SettingsFile);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    private static void SaveSecret(string path, byte[] entropy, string secret)
    {
        Directory.CreateDirectory(Folder);
        if (string.IsNullOrWhiteSpace(secret))
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        var encrypted = ProtectedData.Protect(
            Encoding.UTF8.GetBytes(secret.Trim()),
            entropy,
            DataProtectionScope.CurrentUser);
        File.WriteAllBytes(path, encrypted);
    }

    private static string LoadSecret(string path, byte[] entropy)
    {
        try
        {
            if (!File.Exists(path)) return "";
            var clear = ProtectedData.Unprotect(
                File.ReadAllBytes(path),
                entropy,
                DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(clear);
        }
        catch
        {
            return "";
        }
    }
}
