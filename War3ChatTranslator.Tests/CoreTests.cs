using System.Net;
using System.Text;
using Xunit;

namespace War3ChatTranslator.Tests;

public sealed class GeminiServiceTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int CallCount { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            CallCount++;
            return Task.FromResult(responder(request));
        }
    }

    [Theory]
    [InlineData("gg")]
    [InlineData("ok")]
    [InlineData("mid")]
    [InlineData("rmk")]
    public async Task TranslateAsync_AllowsSameTextResponse_WithoutThrowing(string input)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                $$$"""{"candidates":[{"content":{"parts":[{"text":"{{{input}}}"}]}}]}""",
                Encoding.UTF8,
                "application/json")
        });
        var service = new GeminiService(new HttpClient(handler));

        var result = await service.TranslateAsync("fake-api-key-123456", "gemini-3.5-flash-lite", input, "Vietnamese");

        Assert.Equal(input, result);
        Assert.Equal(1, handler.CallCount);
    }

    [Theory]
    [InlineData("-ap")]
    [InlineData("/w player hi")]
    [InlineData("!ping")]
    [InlineData("12345")]
    [InlineData("???")]
    public async Task TranslateAsync_PassesThroughCommandsAndNonLetters_WithoutApiCall(string input)
    {
        var handler = new StubHandler(_ => throw new InvalidOperationException("Should not call API"));
        var service = new GeminiService(new HttpClient(handler));

        var result = await service.TranslateAsync("fake-api-key-123456", "gemini-3.5-flash-lite", input, "English");

        Assert.Equal(input, result);
        Assert.Equal(0, handler.CallCount);
    }

    [Fact]
    public async Task TranslateAsync_CachesRepeatedTranslations()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(
                """{"candidates":[{"content":{"parts":[{"text":"Phòng thủ đường giữa"}]}}]}""",
                Encoding.UTF8,
                "application/json")
        });
        var service = new GeminiService(new HttpClient(handler));

        var first = await service.TranslateAsync("fake-api-key-123456", "gemini-3.5-flash-lite", "def mid", "Vietnamese");
        var second = await service.TranslateAsync("fake-api-key-123456", "gemini-3.5-flash-lite", "def mid", "Vietnamese");

        Assert.Equal("Phòng thủ đường giữa", first);
        Assert.Equal("Phòng thủ đường giữa", second);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public void ValidateTranslationResult_RejectsLeakedPlaceholders()
    {
        Assert.Null(GeminiService.ValidateTranslationResult("hello", "{text}"));
        Assert.Null(GeminiService.ValidateTranslationResult("hello", "{input}"));
        Assert.Equal("xin chào", GeminiService.ValidateTranslationResult("hello", "\"xin chào\""));
    }

    [Fact]
    public async Task TranslateWithRoutingAsync_FallbacksToCustom_WhenGeminiFails()
    {
        var calls = new List<string>();
        var handler = new StubHandler(req =>
        {
            var host = req.RequestUri!.Host;
            calls.Add(host);
            if (host.Contains("googleapis.com", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                {
                    Content = new StringContent("""{"error":{"message":"Quota exceeded"}}""", Encoding.UTF8, "application/json")
                };
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"choices":[{"message":{"content":"Đẩy đường giữa"}}]}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        var service = new GeminiService(new HttpClient(handler));

        var res = await service.TranslateWithRoutingAsync(
            AiProviderKind.Gemini,
            autoFallback: true,
            "gemini-key-1234567890",
            "gemini-3.5-flash-lite",
            "custom-key",
            "https://custom-ai.example.com/v1/chat/completions",
            "gpt-4o-mini",
            "push mid",
            "Vietnamese");

        Assert.Equal("Đẩy đường giữa", res.Text);
        Assert.Equal(AiProviderKind.Custom, res.UsedProvider);
        Assert.True(res.UsedFallback);
        Assert.Equal(["generativelanguage.googleapis.com", "custom-ai.example.com"], calls);
    }

    [Fact]
    public async Task TranslateWithRoutingAsync_FallbacksToGemini_WhenCustomFails()
    {
        var calls = new List<string>();
        var capturedPrompt = "";
        var handler = new StubHandler(req =>
        {
            var host = req.RequestUri!.Host;
            calls.Add(host);
            if (host.Contains("custom-ai.example.com", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
                {
                    Content = new StringContent("""{"error":{"message":"Upstream unavailable"}}""", Encoding.UTF8, "application/json")
                };
            }
            capturedPrompt = req.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"candidates":[{"content":{"parts":[{"text":"トップを攻撃"}]}}]}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        var service = new GeminiService(new HttpClient(handler));

        var res = await service.TranslateWithRoutingAsync(
            AiProviderKind.Custom,
            autoFallback: true,
            "gemini-key-1234567890",
            "gemini-3.5-flash-lite",
            "",
            "https://custom-ai.example.com/v1/chat/completions",
            "gpt-4o-mini",
            "đánh đường trên",
            "Japanese");

        Assert.Equal("トップを攻撃", res.Text);
        Assert.Equal(AiProviderKind.Gemini, res.UsedProvider);
        Assert.True(res.UsedFallback);
        Assert.Contains("into Japanese", capturedPrompt);
        Assert.Equal(["custom-ai.example.com", "generativelanguage.googleapis.com"], calls);
    }

    [Fact]
    public async Task TranslateWithRoutingAsync_UsesCustomDirectly_WhenSelectedAsPrimary()
    {
        var calls = new List<string>();
        var handler = new StubHandler(req =>
        {
            calls.Add(req.RequestUri!.Host);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"choices":[{"message":{"content":"Attack top lane"}}]}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        var service = new GeminiService(new HttpClient(handler));

        var res = await service.TranslateWithRoutingAsync(
            AiProviderKind.Custom,
            autoFallback: true,
            "gemini-key-1234567890",
            "gemini-3.5-flash-lite",
            "",
            "https://custom-ai.example.com/v1/chat/completions",
            "gpt-4o-mini",
            "đánh đường trên",
            "English");

        Assert.Equal("Attack top lane", res.Text);
        Assert.Equal(AiProviderKind.Custom, res.UsedProvider);
        Assert.False(res.UsedFallback);
        Assert.Equal(["custom-ai.example.com"], calls);
    }

    [Fact]
    public void BuildCustomModelsUri_ResolvesExpectedModelsEndpoint()
    {
        Assert.Equal(
            "https://api.openai.com/v1/models",
            GeminiService.BuildCustomModelsUri("https://api.openai.com/v1/chat/completions")?.ToString());
        Assert.Equal(
            "http://localhost:11434/v1/models",
            GeminiService.BuildCustomModelsUri("http://localhost:11434/v1")?.ToString());
        Assert.Null(GeminiService.BuildCustomModelsUri("not-a-url"));
    }

    [Fact]
    public async Task FetchModels_ParsesGeminiAndOpenAiResponses()
    {
        var handler = new StubHandler(req =>
        {
            if (req.RequestUri!.Host.Contains("googleapis.com", StringComparison.OrdinalIgnoreCase))
            {
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(
                        """{"models":[{"name":"models/gemini-2.5-flash","supportedGenerationMethods":["generateContent"]},{"name":"models/embedding-001","supportedGenerationMethods":["embedContent"]}]}""",
                        Encoding.UTF8,
                        "application/json")
                };
            }
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"data":[{"id":"gpt-4o-mini"},{"id":"deepseek-chat"}]}""",
                    Encoding.UTF8,
                    "application/json")
            };
        });
        var service = new GeminiService(new HttpClient(handler));

        var geminiModels = await service.FetchGeminiModelsAsync("gemini-key-1234567890");
        var customModels = await service.FetchCustomModelsAsync("https://custom-ai.example.com/v1/chat/completions", "sk-test");

        Assert.Equal(["gemini-2.5-flash"], geminiModels);
        Assert.Equal(["gpt-4o-mini", "deepseek-chat"], customModels);
    }

    [Theory]
    [InlineData("Lowji", "lowji", true)]
    [InlineData("Lowji#1234", "lowji", true)]
    [InlineData("Lowji#1234", "Other, Lowji#1234", true)]
    [InlineData("Lowji#9999", "Lowji#1234", false)]
    [InlineData("EnemyPlayer", "lowji, friend", false)]
    [InlineData("Lowji", "", false)]
    public void IsExcludedPlayer_MatchesExactBaseAndCommaList(string chatPlayer, string excluded, bool expected)
    {
        Assert.Equal(expected, ChatMonitor.IsExcludedPlayer(chatPlayer, excluded));
    }

    [Fact]
    public void EscapeSendKeys_EscapesSpecialCharsAndStripsNewlines()
    {
        Assert.Equal("gg {+} push {(}mid{)}{!}{^}{%}{~}{[}{]}{{}{}}",
            NativeMethods.EscapeSendKeys("gg + push (mid)\r\n!^%~[]{}"));
    }

    [Fact]
    public void NormalizeChatForPaste_FlattensNewlinesAndTrims()
    {
        Assert.Equal("push mid now", NativeMethods.NormalizeChatForPaste("  push\r\nmid\nnow  "));
        Assert.Equal("", NativeMethods.NormalizeChatForPaste("   \r\n  "));
    }

    [Fact]
    public void CalculateBottomRightPinPosition_PlacesInsideWorkAreaAboveTaskbar()
    {
        var (x, y) = NativeMethods.CalculateBottomRightPinPosition(0, 0, 1920, 1032, 460, 650, 12);

        Assert.Equal(1920 - 460 - 12, x);
        Assert.Equal(1032 - 650 - 12, y);
    }
}

public sealed class War3MemoryChatReaderTests
{
    [Fact]
    public void ContainsChatMarker_ReturnsFalseWhenNoColorOrChannelMarker()
    {
        var plainUi = Encoding.UTF8.GetBytes("[Tooltip] |cffFFCC00Gold Mine|r");
        Assert.False(War3MemoryChatReader.ContainsChatMarker(plainUi));

        var noColor = Encoding.UTF8.GetBytes("[All] Player1: hello");
        Assert.False(War3MemoryChatReader.ContainsChatMarker(noColor));
    }

    [Fact]
    public void ParseChatLines_ParsesAllChannelsAndStripsInlineColors()
    {
        var padding = new string('X', 2048);
        var raw =
            padding +
            "[All] |cffFF0303PlayerOne: |rpush mid now\n" +
            padding +
            "[Team] |cff20C000Teammate: |rback now\n" +
            "[Observers] |cff0042FFObsNick: |r|cFFFFCC00nice play|r\n" +
            "[Private] |cff1CA7EAHelper: |rxin chào\0";

        var lines = War3MemoryChatReader.ParseChatLines(Encoding.UTF8.GetBytes(raw));

        Assert.Equal(4, lines.Count);
        Assert.Contains(lines, l => l.Player == "PlayerOne" && l.Message == "push mid now" && l.ColorHex == "#FF0303");
        Assert.Contains(lines, l => l.Player == "Teammate" && l.Message == "back now" && l.ColorHex == "#20C000");
        Assert.Contains(lines, l => l.Player == "ObsNick" && l.Message == "nice play" && l.ColorHex == "#0042FF");
        Assert.Contains(lines, l => l.Player == "Helper" && l.Message == "xin chào" && l.ColorHex == "#1CA7EA");
    }

    [Fact]
    public void ParseChatLines_ParsesLobbyJsonAndIgnoresPublicGeneralChat()
    {
        var padding = new string('\0', 128);
        var raw =
            padding +
            "\"gameChat\":{\"name\":\"Lobby\",\"gameName\":\"CHS\",\"members\":[{\"name\":\"theloi194#1903\"}]}" +
            padding +
            "\"message\":{\"content\":\"OK grabbing coffee\",\"type\":\"message\",\"sender\":\"KillerLama66#1789\",\"channelName\":\"CHS\",\"channelDisplayName\":\"CHS\",\"source\":\"gameChat\"}" +
            padding +
            "\"message\":{\"content\":\"đánh bản đồ {v2} \\\"nhanh\\\"\\nnhé\",\"type\":\"message\",\"sender\":\"BanMoi#2026\",\"source\":\"lan\"}" +
            padding +
            "\"message\":{\"content\":\"go top\",\"type\":\"message\",\"sender\":\"Mate#11\",\"source\":\"party\"}" +
            padding +
            "\"message\":{\"content\":\"join room 1\",\"type\":\"message\",\"sender\":\"Friend#22\",\"source\":\"whisper\"}" +
            padding +
            "\"message\":{\"content\":\"spam general\",\"type\":\"message\",\"sender\":\"Stranger#99\",\"source\":\"auroraChat\"}" +
            padding;

        var bytes = Encoding.UTF8.GetBytes(raw);
        Assert.True(War3MemoryChatReader.ContainsChatMarker(bytes));

        var lines = War3MemoryChatReader.ParseChatLines(bytes);

        Assert.Equal(4, lines.Count);
        Assert.Contains(lines, l => l.Player == "KillerLama66#1789" && l.Message == "OK grabbing coffee" && l.ColorHex == "#FFB266");
        Assert.Contains(lines, l => l.Player == "BanMoi#2026" && l.Message == "đánh bản đồ {v2} \"nhanh\" nhé" && l.ColorHex == "#FFB266");
        Assert.Contains(lines, l => l.Player == "Mate#11" && l.Message == "go top" && l.ColorHex == "#7FEAFF");
        Assert.Contains(lines, l => l.Player == "Friend#22" && l.Message == "join room 1" && l.ColorHex == "#FF7FEA");
        Assert.DoesNotContain(lines, l => l.Player == "Stranger#99");
    }

    [Fact]
    public void ContainsChatMarker_IgnoresLobbyMemberListWithoutMessageType()
    {
        var lobbyRoster = Encoding.UTF8.GetBytes(
            "\"gameChat\":{\"name\":\"Lobby\",\"gameName\":\"CHS\",\"members\":[{\"name\":\"Player#1\"}]}");
        Assert.False(War3MemoryChatReader.ContainsChatMarker(lobbyRoster));
    }
}

public sealed class KeyboardAndInputTests
{
    [Fact]
    public void KeyboardInterceptor_HandlesNormalShiftAndInjectedEnter()
    {
        var interceptor = new KeyboardInterceptor { ChatCaptureEnabled = true };

        // Enter thường khi Warcraft foreground -> chặn và mở ô dịch.
        var suppress1 = interceptor.ProcessKeyEvent(NativeMethods.WM_KEYDOWN, NativeMethods.VK_RETURN, false, false, true, out var invoke1);
        Assert.True(suppress1);
        Assert.True(invoke1);
        interceptor.ProcessKeyEvent(NativeMethods.WM_KEYUP, NativeMethods.VK_RETURN, false, false, true, out _);

        // Enter được bơm từ SendInput (injected) -> luôn bỏ qua.
        var suppressInjected = interceptor.ProcessKeyEvent(NativeMethods.WM_KEYDOWN, NativeMethods.VK_RETURN, true, false, true, out var invokeInjected);
        Assert.False(suppressInjected);
        Assert.False(invokeInjected);

        // Shift+Enter -> mở chat gốc của game, không gọi tool.
        var suppressShift = interceptor.ProcessKeyEvent(NativeMethods.WM_KEYDOWN, NativeMethods.VK_RETURN, false, true, true, out var invokeShift);
        Assert.False(suppressShift);
        Assert.False(invokeShift);
        interceptor.ProcessKeyEvent(NativeMethods.WM_KEYUP, NativeMethods.VK_RETURN, false, false, true, out _);

        // Enter tiếp theo dùng để gửi chat gốc -> không chặn.
        var suppressSendNative = interceptor.ProcessKeyEvent(NativeMethods.WM_KEYDOWN, NativeMethods.VK_RETURN, false, false, true, out var invokeNative);
        Assert.False(suppressSendNative);
        Assert.False(invokeNative);
    }

    [Fact]
    public void BuildInputsForText_UsesScanCodesAndUnicodeFallback()
    {
        static short FakeVk(char c) => c switch
        {
            'A' => (short)((1 << 8) | 0x41), // Shift + A
            'a' => 0x41,
            _ => -1
        };
        static uint FakeMap(uint vk) => vk switch
        {
            0x10 => 0x2A,
            0x41 => 0x1E,
            _ => 0
        };

        var inputs = NativeMethods.BuildInputsForText("Aa\r\nă", FakeVk, FakeMap);

        // 'A' = 4 events (Shift down, A down, A up, Shift up); 'a' = 2 events; '\r','\n' skipped; 'ă' = 2 unicode events.
        Assert.Equal(8, inputs.Length);
        Assert.Equal(NativeMethods.KEYEVENTF_UNICODE, inputs[^2].keyboard.flags);
        Assert.Equal((ushort)'ă', inputs[^2].keyboard.scanCode);
    }

    [Fact]
    public void CalculateOverlayBounds_MovesDownByOverlayHeightPlus20Percent()
    {
        var (x, y, width, height) = NativeMethods.CalculateOverlayBounds(100, 50, 1920, 1080);

        var expectedBaseTop = (int)(1080 * 0.14);
        var expectedY = 50 + expectedBaseTop + (int)Math.Round(height * 1.20);
        Assert.Equal(116, x);
        Assert.Equal(expectedY, y);
        Assert.InRange(width, 380, 620);
        Assert.InRange(height, 190, 300);
    }

    [Fact]
    public void OverlayRenderer_TextOnlyHasTransparentBackground_FrameHasFilledPanel()
    {
        var now = DateTime.UtcNow;
        var lines = new[] { new OverlayChatLine("PlayerOne: Đẩy mid", "#FF0303", now) };

        using var textOnlyBmp = OverlayRenderer.RenderBitmap(lines, 400, 200, OverlayDisplayMode.TextOnly, nowUtc: now);
        using var framedBmp = OverlayRenderer.RenderBitmap(lines, 400, 200, OverlayDisplayMode.FrameAndText, nowUtc: now);

        // Góc dưới phải không có chữ phải trong suốt hoàn toàn ở TextOnly, còn FrameAndText có nền mờ.
        Assert.Equal(0, textOnlyBmp.GetPixel(380, 185).A);
        Assert.True(framedBmp.GetPixel(380, 185).A > 150);
    }

    [Fact]
    public void OverlayRenderer_ComputeOpacity_Holds15sThenFadesOut()
    {
        var created = new DateTime(2026, 12, 14, 10, 0, 0, DateTimeKind.Utc);
        Assert.Equal(1f, OverlayRenderer.ComputeOpacity(created, created.AddSeconds(14.9)));
        Assert.Equal(1f, OverlayRenderer.ComputeOpacity(created, created.AddSeconds(15.0)));

        var midFade = OverlayRenderer.ComputeOpacity(created, created.AddSeconds(16.25));
        Assert.InRange(midFade, 0.45f, 0.55f);

        Assert.Equal(0f, OverlayRenderer.ComputeOpacity(created, created.AddSeconds(17.5)));
        Assert.Equal(0f, OverlayRenderer.ComputeOpacity(created, created.AddSeconds(20.0)));
    }
}
