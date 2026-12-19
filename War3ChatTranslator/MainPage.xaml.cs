using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Net.Http;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;
using WinRT.Interop;

namespace War3ChatTranslator;

public sealed partial class MainPage : Page
{
    public ObservableCollection<TranslationItem> TranslationItems { get; } = [];

    private readonly GeminiService _ai = new();
    private readonly KeyboardInterceptor _keyboard = new();
    private readonly object _settingsLock = new();

    private AppSettings _settings = new();
    private string _geminiKey = "";
    private string _customKey = "";
    private ChatMonitor? _monitor;
    private OverlayWindow? _overlay;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _overlayTimer;
    private bool _loadingUi = true;
    private bool _isEnglish;

    public MainPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += (_, _) => ShutdownAutomation();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loadingUi = true;
        try
        {
            _settings = SecureSettings.LoadAppSettings();
            _geminiKey = SecureSettings.LoadApiKey();
            _customKey = SecureSettings.LoadCustomApiKey();
            _isEnglish = string.Equals(_settings.UiLanguage, "en", StringComparison.OrdinalIgnoreCase);

            ApiKeyBox.Text = _geminiKey;
            CustomKeyBox.Text = _customKey;
            CustomEndpointBox.Text = _settings.CustomEndpoint ?? "";

            var customModel = string.IsNullOrWhiteSpace(_settings.CustomModel)
                ? "gpt-4o-mini"
                : _settings.CustomModel;
            SetComboModelText(CustomModelBox, customModel);

            IncomingLanguageBox.Text = string.IsNullOrWhiteSpace(_settings.IncomingTargetLanguage)
                ? "Vietnamese"
                : _settings.IncomingTargetLanguage;
            OutgoingLanguageBox.Text = string.IsNullOrWhiteSpace(_settings.OutgoingTargetLanguage)
                ? "English"
                : _settings.OutgoingTargetLanguage;
            ExcludedPlayerBox.Text = _settings.ExcludedPlayerNames ?? "";

            PrimaryProviderBox.SelectedIndex = _settings.PrimaryProvider == AiProviderKind.Custom ? 1 : 0;
            FallbackToggle.IsOn = _settings.AutoFallback;
            SetComboModelText(GeminiModelBox, _settings.GeminiModel);

            var modeIndex = _settings.OverlayMode == OverlayDisplayMode.TextOnly ? 1 : 0;
            OverlayModeQuickBox.SelectedIndex = modeIndex;
            OverlayModeSettingsBox.SelectedIndex = modeIndex;
            OverlayToggle.IsOn = _settings.OverlayEnabled;
            PinButton.IsChecked = _settings.IsPinnedToCorner;
            ApplyPinVisuals(_settings.IsPinnedToCorner);

            ApplyUiLanguage();
            UpdateTabStyles(isChatTab: true);
            UpdateProviderBadge();
        }
        finally
        {
            _loadingUi = false;
        }

        _keyboard.ChatRequested += OnChatRequested;
        _keyboard.Start();

        if ((Application.Current as App)?.MainWindow is MainWindow mainWindow)
        {
            mainWindow.Closed += (_, _) => ShutdownAutomation();
            if (_settings.IsPinnedToCorner)
            {
                mainWindow.SetPinnedToCorner(true);
            }
        }

        _overlayTimer = DispatcherQueue.CreateTimer();
        _overlayTimer.Interval = TimeSpan.FromMilliseconds(150);
        _overlayTimer.Tick += (_, _) => SyncOverlayPlacement();

        var hasGemini = !string.IsNullOrWhiteSpace(_geminiKey);
        var hasCustom = !string.IsNullOrWhiteSpace(_settings.CustomEndpoint);
        if (hasGemini || hasCustom)
        {
            SetStatus(T("Sẵn sàng theo dõi Warcraft III.", "Ready to watch Warcraft III."), StatusKind.Success);
            AutoToggle.IsOn = true;
            StartAutomation();
        }
        else
        {
            SetStatus(T("Nhập API key ở tab Cài đặt AI để bắt đầu.", "Enter an API key in AI Settings to start."), StatusKind.Info);
        }

        _ = AutoLoadAllModelsAsync();
    }

    private string T(string vi, string en) => _isEnglish ? en : vi;

    private void UiLangButton_Click(object sender, RoutedEventArgs e)
    {
        _isEnglish = !_isEnglish;
        ApplyUiLanguage();
        PersistSettingsFromUi();
        _overlay?.SetUiLanguage(_isEnglish);
    }

    private async void DonateButton_Click(object sender, RoutedEventArgs e)
    {
        await Launcher.LaunchUriAsync(new Uri("https://theloi.io.vn/pay"));
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        var pinned = PinButton.IsChecked == true;
        ApplyPinVisuals(pinned);
        if ((Application.Current as App)?.MainWindow is MainWindow mainWindow)
        {
            mainWindow.SetPinnedToCorner(pinned);
        }
        PersistSettingsFromUi();
        SetStatus(
            pinned
                ? T("Đã ghim cửa sổ ở góc dưới phải.", "Pinned window to bottom-right corner.")
                : T("Đã bỏ ghim cửa sổ.", "Unpinned window."),
            StatusKind.Info);
    }

    private void ApplyPinVisuals(bool pinned)
    {
        PinIcon.Glyph = pinned ? "\uE840" : "\uE718";
        PinButton.Background = new SolidColorBrush(pinned
            ? Color.FromArgb(255, 76, 59, 22)
            : Color.FromArgb(255, 43, 34, 16));
        PinButton.BorderBrush = new SolidColorBrush(pinned
            ? Color.FromArgb(255, 236, 203, 96)
            : Color.FromArgb(255, 184, 144, 48));
    }

    private void ApplyUiLanguage()
    {
        _loadingUi = true;
        try
        {
            UiLangButton.Content = _isEnglish ? "EN" : "VI";
            ChatTabButton.Content = T("Dịch Chat", "Chat");
            AiTabButton.Content = T("Cài đặt AI", "AI Settings");

            HistoryHeaderText.Text = T("LỊCH SỬ CHAT", "CHAT HISTORY");
            ShiftHintText.Text = T("Shift+Enter: chat gốc", "Shift+Enter: native chat");
            SendButton.Content = T("Dịch & Gửi", "Translate & Send");

            AutoToggle.OffContent = T("Tắt", "Off");
            AutoToggle.OnContent = T("Theo dõi", "Watch");
            OverlayToggle.OffContent = T("Ẩn HUD", "HUD Off");
            OverlayToggle.OnContent = "Overlay";

            var quickIdx = Math.Max(0, OverlayModeQuickBox.SelectedIndex);
            OverlayModeQuickBox.Items[0] = T("Cả khung", "Boxed");
            OverlayModeQuickBox.Items[1] = T("Chỉ text", "Text only");
            OverlayModeQuickBox.SelectedIndex = quickIdx;

            var setIdx = Math.Max(0, OverlayModeSettingsBox.SelectedIndex);
            OverlayModeSettingsBox.Items[0] = T("Cả khung overlay", "Boxed overlay");
            OverlayModeSettingsBox.Items[1] = T("Chỉ text (trong suốt)", "Text only (transparent)");
            OverlayModeSettingsBox.SelectedIndex = setIdx;

            LangCardHeader.Text = T("NGÔN NGỮ DỊCH & TÀI KHOẢN", "LANGUAGES & ACCOUNT");
            IncomingLanguageBox.Header = T("Chat đến dịch sang", "Incoming target language");
            IncomingLanguageBox.PlaceholderText = T("VD: Vietnamese, English", "e.g. Vietnamese, English");
            OutgoingLanguageBox.Header = T("Chat đi dịch sang", "Outgoing target language");
            OutgoingLanguageBox.PlaceholderText = T("VD: English, Chinese", "e.g. English, Chinese");
            ExcludedPlayerBox.Header = T(
                "Tên tài khoản loại trừ (không dịch chat của chính bạn)",
                "Excluded player name(s) (skip self-chat)");
            ExcludedPlayerBox.PlaceholderText = T(
                "VD: TenCuaBan hoặc Ten#1234 (cách nhau dấu ,)",
                "e.g. YourName or Name#1234 (comma-separated)");

            AiSourceHeader.Text = T("NGUỒN AI & FALLBACK 2 CHIỀU", "AI SOURCE & 2-WAY FALLBACK");
            PrimaryProviderBox.Header = T("AI mặc định", "Default AI");
            FallbackToggle.Header = T("Tự động fallback 2 chiều (Gemini ⇄ AI Custom)", "Auto 2-way fallback (Gemini ⇄ AI Custom)");
            FallbackToggle.OffContent = T("Tắt", "Off");
            FallbackToggle.OnContent = T("Bật", "On");

            TestCardHeader.Text = T("KIỂM TRA TEST DỊCH", "TEST TRANSLATION");
            TestSampleBox.PlaceholderText = T("Nhập câu thử nghiệm…", "Enter sample text…");
            TestTranslateButton.Content = T("Test dịch", "Test Translate");

            GeminiCardHeader.Text = T("CẤU HÌNH GEMINI", "GEMINI SETTINGS");
            ApiKeyBox.Header = "Gemini API key";
            GeminiModelBox.Header = T("Model Gemini", "Gemini Model");
            SaveGeminiButton.Content = T("Lưu & Test", "Save & Test");

            CustomCardHeader.Text = T("CẤU HÌNH AI CUSTOM", "AI CUSTOM SETTINGS");
            CustomHintText.Text = T(
                "Chuẩn OpenAI /v1/chat/completions (VD: OpenAI, OpenRouter, Ollama…)",
                "OpenAI-compatible /v1/chat/completions (e.g. OpenAI, OpenRouter, Ollama…)");
            CustomEndpointBox.Header = "Endpoint URL";
            CustomKeyBox.Header = T("API Key (Bearer token, để trống nếu không cần)", "API Key (Bearer token, optional)");
            CustomModelBox.Header = T("Model AI Custom", "AI Custom Model");
            SaveCustomButton.Content = T("Lưu & Test", "Save & Test");

            var refreshTip = T("Tải lại danh sách model", "Reload models");
            ToolTipService.SetToolTip(RefreshGeminiModelsButton, refreshTip);
            ToolTipService.SetToolTip(RefreshCustomModelsButton, refreshTip);
            ToolTipService.SetToolTip(DonateButton, T(
                "Ủng hộ tác giả (https://theloi.io.vn/pay)",
                "Support the author (https://theloi.io.vn/pay)"));
            ToolTipService.SetToolTip(PinButton, T(
                "Ghim cửa sổ ở góc dưới phải (Always on top)",
                "Pin window to bottom-right corner (Always on top)"));

            OverlayCardHeader.Text = T("HIỂN THỊ OVERLAY TRONG GAME", "IN-GAME OVERLAY");
            OverlayModeSettingsBox.Header = T("Kiểu Overlay (click xuyên qua)", "Overlay mode (click-through)");

            UpdateOutgoingPlaceholder();
        }
        finally
        {
            _loadingUi = false;
        }
    }

    private async Task AutoLoadAllModelsAsync()
    {
        if (_geminiKey.Length >= 16)
        {
            await LoadGeminiModelsAsync(_geminiKey, silent: true);
        }
        if (!string.IsNullOrWhiteSpace(_settings.CustomEndpoint))
        {
            await LoadCustomModelsAsync(_settings.CustomEndpoint, _customKey, silent: true);
        }
    }

    private async Task LoadGeminiModelsAsync(string apiKey, bool silent)
    {
        if (string.IsNullOrWhiteSpace(apiKey) || apiKey.Trim().Length < 16) return;
        RefreshGeminiModelsButton.IsEnabled = false;
        try
        {
            var models = await _ai.FetchGeminiModelsAsync(apiKey);
            if (models.Count > 0)
            {
                var current = GetComboModelText(GeminiModelBox, "gemini-3.5-flash-lite");
                PopulateModelComboBox(GeminiModelBox, models, current);
                if (!silent)
                {
                    SetStatus(T($"Đã tải {models.Count} model Gemini.", $"Loaded {models.Count} Gemini models."), StatusKind.Success);
                }
            }
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                SetStatus(T($"Không tải được model Gemini: {FriendlyError(ex)}", $"Failed to load Gemini models: {FriendlyError(ex)}"), StatusKind.Warning);
            }
        }
        finally
        {
            RefreshGeminiModelsButton.IsEnabled = true;
        }
    }

    private async Task LoadCustomModelsAsync(string endpoint, string apiKey, bool silent)
    {
        if (GeminiService.BuildCustomModelsUri(endpoint) is null) return;
        RefreshCustomModelsButton.IsEnabled = false;
        try
        {
            var models = await _ai.FetchCustomModelsAsync(endpoint, apiKey);
            if (models.Count > 0)
            {
                var current = GetComboModelText(CustomModelBox, "gpt-4o-mini");
                PopulateModelComboBox(CustomModelBox, models, current);
                if (!silent)
                {
                    SetStatus(T($"Đã tải {models.Count} model AI Custom.", $"Loaded {models.Count} AI Custom models."), StatusKind.Success);
                }
            }
        }
        catch (Exception ex)
        {
            if (!silent)
            {
                SetStatus(T($"Không tải được model AI Custom: {FriendlyError(ex)}", $"Failed to load AI Custom models: {FriendlyError(ex)}"), StatusKind.Warning);
            }
        }
        finally
        {
            RefreshCustomModelsButton.IsEnabled = true;
        }
    }

    private void PopulateModelComboBox(ComboBox box, IReadOnlyList<string> models, string currentModel)
    {
        _loadingUi = true;
        try
        {
            box.Items.Clear();
            foreach (var model in models)
            {
                box.Items.Add(model);
            }

            if (!string.IsNullOrWhiteSpace(currentModel))
            {
                var matchIndex = -1;
                for (var i = 0; i < box.Items.Count; i++)
                {
                    if (string.Equals(box.Items[i]?.ToString(), currentModel, StringComparison.OrdinalIgnoreCase))
                    {
                        matchIndex = i;
                        break;
                    }
                }

                if (matchIndex >= 0)
                {
                    box.SelectedIndex = matchIndex;
                    box.Text = box.Items[matchIndex]?.ToString() ?? currentModel;
                }
                else
                {
                    box.Items.Insert(0, currentModel);
                    box.SelectedIndex = 0;
                    box.Text = currentModel;
                }
            }
            else if (box.Items.Count > 0)
            {
                box.SelectedIndex = 0;
                box.Text = box.Items[0]?.ToString() ?? "";
            }
        }
        finally
        {
            _loadingUi = false;
        }
        PersistSettingsFromUi();
    }

    private void ChatTab_Click(object sender, RoutedEventArgs e)
    {
        if (!_loadingUi) PersistSettingsFromUi();
        ChatPanel.Visibility = Visibility.Visible;
        SettingsPanel.Visibility = Visibility.Collapsed;
        UpdateTabStyles(isChatTab: true);
    }

    private void AiTab_Click(object sender, RoutedEventArgs e)
    {
        ChatPanel.Visibility = Visibility.Collapsed;
        SettingsPanel.Visibility = Visibility.Visible;
        UpdateTabStyles(isChatTab: false);
    }

    private void UpdateTabStyles(bool isChatTab)
    {
        var activeBg = new SolidColorBrush(Color.FromArgb(255, 42, 34, 18));
        var activeBorder = new SolidColorBrush(Color.FromArgb(255, 212, 175, 55));
        var activeFg = new SolidColorBrush(Color.FromArgb(255, 242, 215, 126));

        var idleBg = new SolidColorBrush(Colors.Transparent);
        var idleBorder = new SolidColorBrush(Colors.Transparent);
        var idleFg = new SolidColorBrush(Color.FromArgb(255, 143, 152, 168));

        ChatTabButton.Background = isChatTab ? activeBg : idleBg;
        ChatTabButton.BorderBrush = isChatTab ? activeBorder : idleBorder;
        ChatTabButton.Foreground = isChatTab ? activeFg : idleFg;

        AiTabButton.Background = !isChatTab ? activeBg : idleBg;
        AiTabButton.BorderBrush = !isChatTab ? activeBorder : idleBorder;
        AiTabButton.Foreground = !isChatTab ? activeFg : idleFg;
    }

    private void SettingsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi) return;
        PersistSettingsFromUi();
        UpdateProviderBadge();
    }

    private void FallbackToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        PersistSettingsFromUi();
        UpdateProviderBadge();
    }

    private void SettingsInput_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        PersistSettingsFromUi();
        UpdateOutgoingPlaceholder();
    }

    private async void GeminiConfig_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        var key = ApiKeyBox.Text.Trim();
        if (key.Length >= 16 && !string.Equals(key, _geminiKey, StringComparison.Ordinal))
        {
            _geminiKey = key;
            SecureSettings.SaveApiKey(key);
            await LoadGeminiModelsAsync(key, silent: true);
        }
    }

    private async void CustomConfig_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        PersistSettingsFromUi();
        var endpoint = CustomEndpointBox.Text.Trim();
        var key = CustomKeyBox.Text.Trim();
        if (!string.Equals(key, _customKey, StringComparison.Ordinal))
        {
            _customKey = key;
            SecureSettings.SaveCustomApiKey(key);
        }
        if (GeminiService.BuildCustomModelsUri(endpoint) is not null)
        {
            await LoadCustomModelsAsync(endpoint, key, silent: true);
        }
    }

    private async void RefreshGeminiModels_Click(object sender, RoutedEventArgs e)
    {
        var key = ApiKeyBox.Text.Trim();
        if (key.Length < 16)
        {
            SetStatus(T("Nhập Gemini API key hợp lệ để tải model.", "Enter a valid Gemini API key first."), StatusKind.Warning);
            return;
        }
        await LoadGeminiModelsAsync(key, silent: false);
    }

    private async void RefreshCustomModels_Click(object sender, RoutedEventArgs e)
    {
        var endpoint = CustomEndpointBox.Text.Trim();
        if (GeminiService.BuildCustomModelsUri(endpoint) is null)
        {
            SetStatus(T("Nhập Endpoint URL hợp lệ để tải model.", "Enter a valid Endpoint URL first."), StatusKind.Warning);
            return;
        }
        await LoadCustomModelsAsync(endpoint, CustomKeyBox.Text.Trim(), silent: false);
    }

    private void OverlayModeQuickBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi) return;
        SyncOverlayMode(OverlayModeQuickBox.SelectedIndex);
    }

    private void OverlayModeSettingsBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingUi) return;
        SyncOverlayMode(OverlayModeSettingsBox.SelectedIndex);
    }

    private void SyncOverlayMode(int index)
    {
        _loadingUi = true;
        try
        {
            OverlayModeQuickBox.SelectedIndex = index;
            OverlayModeSettingsBox.SelectedIndex = index;
        }
        finally
        {
            _loadingUi = false;
        }

        PersistSettingsFromUi();
        _overlay?.SetDisplayMode(index == 1 ? OverlayDisplayMode.TextOnly : OverlayDisplayMode.FrameAndText);
        SyncOverlayPlacement();
    }

    private void PersistSettingsFromUi()
    {
        var updated = new AppSettings
        {
            UiLanguage = _isEnglish ? "en" : "vi",
            PrimaryProvider = PrimaryProviderBox.SelectedIndex == 1 ? AiProviderKind.Custom : AiProviderKind.Gemini,
            AutoFallback = FallbackToggle.IsOn,
            GeminiModel = GetComboModelText(GeminiModelBox, "gemini-3.5-flash-lite"),
            CustomEndpoint = CustomEndpointBox.Text.Trim(),
            CustomModel = GetComboModelText(CustomModelBox, "gpt-4o-mini"),
            IncomingTargetLanguage = string.IsNullOrWhiteSpace(IncomingLanguageBox.Text)
                ? "Vietnamese"
                : IncomingLanguageBox.Text.Trim(),
            OutgoingTargetLanguage = string.IsNullOrWhiteSpace(OutgoingLanguageBox.Text)
                ? "English"
                : OutgoingLanguageBox.Text.Trim(),
            ExcludedPlayerNames = ExcludedPlayerBox.Text.Trim(),
            OverlayMode = OverlayModeQuickBox.SelectedIndex == 1 ? OverlayDisplayMode.TextOnly : OverlayDisplayMode.FrameAndText,
            OverlayEnabled = OverlayToggle.IsOn,
            IsPinnedToCorner = PinButton.IsChecked == true
        };

        lock (_settingsLock)
        {
            _settings = updated;
        }
        SecureSettings.SaveAppSettings(updated);
    }

    private AppSettings GetSettingsSnapshot()
    {
        lock (_settingsLock)
        {
            return new AppSettings
            {
                UiLanguage = _settings.UiLanguage,
                PrimaryProvider = _settings.PrimaryProvider,
                AutoFallback = _settings.AutoFallback,
                GeminiModel = _settings.GeminiModel,
                CustomEndpoint = _settings.CustomEndpoint,
                CustomModel = _settings.CustomModel,
                IncomingTargetLanguage = _settings.IncomingTargetLanguage,
                OutgoingTargetLanguage = _settings.OutgoingTargetLanguage,
                ExcludedPlayerNames = _settings.ExcludedPlayerNames,
                OverlayMode = _settings.OverlayMode,
                OverlayEnabled = _settings.OverlayEnabled,
                IsPinnedToCorner = _settings.IsPinnedToCorner
            };
        }
    }

    private void UpdateProviderBadge()
    {
        var cfg = GetSettingsSnapshot();
        ProviderBadge.Text = cfg.PrimaryProvider == AiProviderKind.Gemini
            ? (cfg.AutoFallback ? "Gemini ⇄ Custom" : "Gemini")
            : (cfg.AutoFallback ? "Custom ⇄ Gemini" : "AI Custom");
    }

    private void UpdateOutgoingPlaceholder()
    {
        var outLang = GetSettingsSnapshot().OutgoingTargetLanguage;
        OutgoingBox.PlaceholderText = T(
            $"Enter trong game/phòng host → dịch sang {outLang}",
            $"Press Enter in-game/lobby to translate → {outLang}");
    }

    private async void TestTranslate_Click(object sender, RoutedEventArgs e)
    {
        var sample = TestSampleBox.Text.Trim();
        if (sample.Length == 0)
        {
            TestResultText.Text = T("Nhập câu mẫu để test dịch.", "Enter sample text to test.");
            return;
        }

        PersistSettingsFromUi();
        _geminiKey = ApiKeyBox.Text.Trim();
        _customKey = CustomKeyBox.Text.Trim();
        var cfg = GetSettingsSnapshot();

        SetBusy(true, T("Đang test dịch…", "Testing translation…"));
        TestResultText.Foreground = new SolidColorBrush(Color.FromArgb(255, 155, 163, 176));
        TestResultText.Text = T("Đang gửi yêu cầu…", "Sending request…");

        var sw = Stopwatch.StartNew();
        try
        {
            var res = await _ai.TranslateWithRoutingAsync(
                cfg.PrimaryProvider,
                cfg.AutoFallback,
                _geminiKey,
                cfg.GeminiModel,
                _customKey,
                cfg.CustomEndpoint,
                cfg.CustomModel,
                sample,
                cfg.IncomingTargetLanguage);
            sw.Stop();

            var provider = res.UsedProvider == AiProviderKind.Gemini ? "Gemini" : "AI Custom";
            var fb = res.UsedFallback ? " • Fallback" : "";
            TestResultText.Foreground = new SolidColorBrush(Color.FromArgb(255, 63, 185, 80));
            TestResultText.Text = $"{res.Text}  ({sw.ElapsedMilliseconds} ms • {provider}{fb})";
            SetStatus(T("Test dịch thành công.", "Translation test passed."), res.UsedFallback ? StatusKind.Warning : StatusKind.Success);
        }
        catch (Exception ex)
        {
            sw.Stop();
            TestResultText.Foreground = new SolidColorBrush(Color.FromArgb(255, 248, 113, 113));
            TestResultText.Text = FriendlyError(ex);
            SetStatus(T("Test dịch thất bại.", "Translation test failed."), StatusKind.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void SaveGemini_Click(object sender, RoutedEventArgs e)
    {
        var key = ApiKeyBox.Text.Trim();
        if (key.Length < 16)
        {
            SetStatus(T("API key Gemini chưa hợp lệ.", "Invalid Gemini API key."), StatusKind.Error);
            return;
        }

        PersistSettingsFromUi();
        var cfg = GetSettingsSnapshot();
        SetBusy(true, T("Đang kiểm tra kết nối Gemini…", "Testing Gemini connection…"));
        try
        {
            await _ai.TranslateWithGeminiAsync(key, cfg.GeminiModel, "hello", cfg.IncomingTargetLanguage);
            SecureSettings.SaveApiKey(key);
            _geminiKey = key;
            await LoadGeminiModelsAsync(key, silent: true);
            SetStatus(T("Gemini đã kết nối và lưu mã hóa.", "Gemini connected & encrypted."), StatusKind.Success);
        }
        catch (Exception ex)
        {
            SetStatus(T($"Lỗi Gemini: {FriendlyError(ex)}", $"Gemini error: {FriendlyError(ex)}"), StatusKind.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void SaveCustom_Click(object sender, RoutedEventArgs e)
    {
        PersistSettingsFromUi();
        var cfg = GetSettingsSnapshot();
        var key = CustomKeyBox.Text.Trim();
        SetBusy(true, T("Đang kiểm tra kết nối AI Custom…", "Testing AI Custom connection…"));
        try
        {
            await _ai.TranslateWithCustomAiAsync(key, cfg.CustomEndpoint, cfg.CustomModel, "hello", cfg.IncomingTargetLanguage);
            SecureSettings.SaveCustomApiKey(key);
            _customKey = key;
            await LoadCustomModelsAsync(cfg.CustomEndpoint, key, silent: true);
            SetStatus(T("AI Custom đã kết nối và lưu cấu hình.", "AI Custom connected & saved."), StatusKind.Success);
        }
        catch (Exception ex)
        {
            SetStatus(T($"Lỗi AI Custom: {FriendlyError(ex)}", $"AI Custom error: {FriendlyError(ex)}"), StatusKind.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void AutoToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        _keyboard.ChatCaptureEnabled = AutoToggle.IsOn;
        if (AutoToggle.IsOn)
        {
            var cfg = GetSettingsSnapshot();
            var hasGemini = !string.IsNullOrWhiteSpace(_geminiKey);
            var hasCustom = !string.IsNullOrWhiteSpace(cfg.CustomEndpoint);
            if (!hasGemini && !hasCustom)
            {
                AutoToggle.IsOn = false;
                AiTab_Click(sender, e);
                ApiKeyBox.Focus(FocusState.Programmatic);
                SetStatus(T("Cần cấu hình Gemini hoặc AI Custom.", "Configure Gemini or AI Custom first."), StatusKind.Warning);
                return;
            }
            StartAutomation();
        }
        else
        {
            StopAutomation();
        }
    }

    private void StartAutomation()
    {
        if (_monitor is not null) return;

        _keyboard.ChatCaptureEnabled = true;
        _monitor = new ChatMonitor(_ai, GetSettingsSnapshot, () => _geminiKey, () => _customKey);
        _monitor.TranslationReady += OnTranslationReady;
        _monitor.StatusChanged += OnMonitorStatus;
        _monitor.Start();

        SetStatus(T("Đang theo dõi Warcraft III. Enter mở ô dịch.", "Watching Warcraft III. Press Enter to translate."), StatusKind.Success);
        UpdateOverlayState();
    }

    private void OverlayToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loadingUi) return;
        PersistSettingsFromUi();
        UpdateOverlayState();
    }

    private void UpdateOverlayState()
    {
        if (AutoToggle is null || OverlayToggle is null) return;

        var shouldRun = AutoToggle.IsOn && OverlayToggle.IsOn;
        if (shouldRun)
        {
            var mode = GetSettingsSnapshot().OverlayMode;
            _overlay ??= new OverlayWindow(mode, _isEnglish);
            _overlay.SetUiLanguage(_isEnglish);
            _overlay.SetDisplayMode(mode);
            _overlayTimer?.Start();
            SyncOverlayPlacement();
        }
        else
        {
            _overlayTimer?.Stop();
            _overlay?.Hide();
        }
    }

    private void SyncOverlayPlacement()
    {
        if (_overlay is null) return;
        if (AutoToggle.IsOn &&
            OverlayToggle.IsOn &&
            NativeMethods.IsWarcraftForeground() &&
            NativeMethods.TryGetWarcraftClientBounds(out var cx, out var cy, out var cw, out var ch))
        {
            var (ox, oy, ow, oh) = NativeMethods.CalculateOverlayBounds(cx, cy, cw, ch);
            _overlay.UpdatePlacement(ox, oy, ow, oh, visible: true);
        }
        else
        {
            _overlay.Hide();
        }
    }

    private void StopAutomation()
    {
        _overlayTimer?.Stop();
        _overlay?.Hide();
        if (_monitor is null) return;
        _monitor.TranslationReady -= OnTranslationReady;
        _monitor.StatusChanged -= OnMonitorStatus;
        _monitor.Dispose();
        _monitor = null;
        SetStatus(T("Đã tạm dừng theo dõi.", "Paused watching."), StatusKind.Info);
    }

    private void ShutdownAutomation()
    {
        StopAutomation();
        _overlay?.Dispose();
        _overlay = null;
        _keyboard.ChatRequested -= OnChatRequested;
        _keyboard.Stop();
    }

    private void OnChatRequested() => DispatcherQueue.TryEnqueue(() =>
    {
        var window = (Application.Current as App)?.MainWindow;
        if (window is null) return;

        ChatTab_Click(this, new RoutedEventArgs());
        window.Activate();
        NativeMethods.BringTranslatorToFront(WindowNative.GetWindowHandle(window));
        OutgoingBox.Focus(FocusState.Keyboard);
        OutgoingBox.Select(OutgoingBox.Text.Length, 0);
    });

    private void OnTranslationReady(TranslatedChatEvent item) => DispatcherQueue.TryEnqueue(() =>
    {
        var entry = new TranslationItem(
            item.Original,
            item.Translated,
            item.PlayerName,
            item.Direction,
            item.ColorHex);
        TranslationItems.Insert(0, entry);
        while (TranslationItems.Count > 500)
        {
            TranslationItems.RemoveAt(TranslationItems.Count - 1);
        }
        _overlay?.AddMessage(new OverlayChatLine(entry.DisplayText, entry.ColorHex, DateTime.UtcNow));
        SyncOverlayPlacement();
    });

    private void OnMonitorStatus(string message) => DispatcherQueue.TryEnqueue(() =>
    {
        var kind = message.Contains("fallback", StringComparison.OrdinalIgnoreCase)
            ? StatusKind.Warning
            : message.StartsWith("Lỗi", StringComparison.OrdinalIgnoreCase) || message.Contains("error", StringComparison.OrdinalIgnoreCase)
                ? StatusKind.Error
                : StatusKind.Success;
        SetStatus(message, kind);
    });

    private async void SendButton_Click(object sender, RoutedEventArgs e) => await TranslateAndSendAsync();

    private async void OutgoingBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Enter)
        {
            e.Handled = true;
            await TranslateAndSendAsync();
        }
        else if (e.Key == VirtualKey.Escape)
        {
            e.Handled = true;
            OutgoingBox.Text = "";
            NativeMethods.FocusWarcraft();
        }
    }

    private async Task TranslateAndSendAsync()
    {
        var input = OutgoingBox.Text.Trim();
        if (input.Length == 0) return;

        PersistSettingsFromUi();
        var cfg = GetSettingsSnapshot();
        var outLang = string.IsNullOrWhiteSpace(cfg.OutgoingTargetLanguage) ? "English" : cfg.OutgoingTargetLanguage;
        SetBusy(true, T($"Đang dịch → {outLang}…", $"Translating → {outLang}…"));
        try
        {
            var res = await _ai.TranslateWithRoutingAsync(
                cfg.PrimaryProvider,
                cfg.AutoFallback,
                _geminiKey,
                cfg.GeminiModel,
                _customKey,
                cfg.CustomEndpoint,
                cfg.CustomModel,
                input,
                outLang);

            var youLabel = T("Bạn", "You");
            var entry = new TranslationItem(input, res.Text, youLabel, res.UsedFallback ? "FALLBACK" : "OUT", "#3F81F5");
            TranslationItems.Insert(0, entry);
            OutgoingBox.Text = "";
            _monitor?.RegisterOutgoingEcho(res.Text);
            await NativeMethods.SendWarcraftChatAsync(res.Text);
            var fallbackName = res.UsedProvider == AiProviderKind.Gemini ? "Gemini" : "AI Custom";
            SetStatus(
                res.UsedFallback
                    ? T($"Đã gửi qua fallback {fallbackName}: {res.Text}", $"Sent via fallback {fallbackName}: {res.Text}")
                    : T($"Đã gửi: {res.Text}", $"Sent: {res.Text}"),
                res.UsedFallback ? StatusKind.Warning : StatusKind.Success);
        }
        catch (Exception ex)
        {
            SetStatus(T($"Không gửi được: {FriendlyError(ex)}", $"Send failed: {FriendlyError(ex)}"), StatusKind.Error);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private void SetBusy(bool busy, string? message = null)
    {
        SendButton.IsEnabled = !busy;
        SaveGeminiButton.IsEnabled = !busy;
        SaveCustomButton.IsEnabled = !busy;
        TestTranslateButton.IsEnabled = !busy;
        SendButton.Content = busy ? T("Đang dịch…", "Translating…") : T("Dịch & Gửi", "Translate & Send");
        if (message is not null) SetStatus(message, StatusKind.Info);
    }

    private enum StatusKind { Info, Success, Warning, Error }

    private void SetStatus(string message, StatusKind kind)
    {
        StatusText.Text = message;
        StatusDot.Fill = kind switch
        {
            StatusKind.Success => new SolidColorBrush(Color.FromArgb(255, 63, 185, 80)),
            StatusKind.Warning => new SolidColorBrush(Color.FromArgb(255, 245, 158, 11)),
            StatusKind.Error => new SolidColorBrush(Color.FromArgb(255, 248, 113, 113)),
            _ => new SolidColorBrush(Color.FromArgb(255, 212, 175, 55))
        };
    }

    private static string GetComboModelText(ComboBox box, string fallback)
    {
        if (!string.IsNullOrWhiteSpace(box.Text)) return box.Text.Trim();
        if (box.SelectedItem?.ToString() is { Length: > 0 } sel) return sel.Trim();
        return fallback;
    }

    private static void SetComboModelText(ComboBox box, string value)
    {
        var target = string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
        for (var i = 0; i < box.Items.Count; i++)
        {
            if (string.Equals(box.Items[i]?.ToString(), target, StringComparison.OrdinalIgnoreCase))
            {
                box.SelectedIndex = i;
                box.Text = box.Items[i]?.ToString() ?? target;
                return;
            }
        }
        if (target.Length > 0)
        {
            box.Items.Insert(0, target);
            box.SelectedIndex = 0;
            box.Text = target;
        }
    }

    private string FriendlyError(Exception ex) => ex switch
    {
        HttpRequestException h when h.StatusCode is not null => $"HTTP {(int)h.StatusCode} ({h.Message})",
        TaskCanceledException => T("Hết thời gian chờ phản hồi AI.", "AI request timed out."),
        _ => ex.Message
    };
}

public sealed class TranslationItem
{
    private SolidColorBrush? _playerBrush;

    public TranslationItem() { }

    public TranslationItem(
        string original,
        string translated,
        string playerName = "Player",
        string direction = "AUTO",
        string colorHex = "#E8E8E8")
    {
        Original = original;
        Translated = translated;
        PlayerName = playerName;
        Direction = direction;
        Time = DateTime.Now.ToString("HH:mm:ss");
        ColorHex = colorHex;
    }

    public string Original { get; set; } = "";
    public string Translated { get; set; } = "";
    public string PlayerName { get; set; } = "Player";
    public string Direction { get; set; } = "AUTO";
    public string Time { get; set; } = "";
    public string ColorHex { get; set; } = "#E8E8E8";
    public string DisplayText => $"{PlayerName}: {Translated}";
    public string OriginalSubtitle => Original;
    public Visibility HasSubtitle =>
        !string.IsNullOrWhiteSpace(Original) && !string.Equals(Original, Translated, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;

    public SolidColorBrush PlayerBrush => _playerBrush ??= new SolidColorBrush(ParseColor(ColorHex));

    private static Color ParseColor(string hex)
    {
        try
        {
            hex = hex.TrimStart('#');
            return Color.FromArgb(
                255,
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex.Substring(2, 2), 16),
                Convert.ToByte(hex.Substring(4, 2), 16));
        }
        catch
        {
            return Colors.White;
        }
    }
}
