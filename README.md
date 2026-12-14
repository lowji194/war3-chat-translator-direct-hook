<p align="center">
  <img src="War3ChatTranslator/Assets/AppLogo.png" width="128" alt="War3 Chat Translator Logo" />
</p>

# War3 Chat Translator — Direct Hook

Real-time bilingual chat translator and click-through in-game overlay for **Warcraft III (Classic & Reforged)**.  
Công cụ dịch chat theo thời gian thực kèm overlay click-through trong game cho **Warcraft III (Classic & Reforged)**.

---

## English

### Overview
**War3 Chat Translator** reads in-game chat directly from `Warcraft III.exe` memory (`ReadProcessMemory`, read-only — no memory writes, no DLL injection) for low-latency translation without slow screen OCR, and lets you type in your native language and send translated messages back into the game.

### Key Features
- **Low-Latency Read-Only Memory Reader:** Scans `[All]`, `[Allies]`, `[Team]`, `[Observers]`, and `[Private]` chat lines every `300 ms` using reusable buffers and span pre-filtering.
- **Click-Through In-Game Overlay:** Per-pixel alpha layered HUD (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) that never steals focus or blocks mouse clicks, with two modes:
  - **Boxed overlay:** Warcraft-inspired dark frame with gold border.
  - **Text only:** Fully transparent background with outlined colored text.
- **Dual AI & 2-Way Auto Fallback:** Supports **Google Gemini** and **AI Custom** (any OpenAI-compatible `/v1/chat/completions` endpoint such as OpenAI, OpenRouter, or local Ollama), with automatic model discovery and `Gemini ⇄ AI Custom` fallback.
- **Custom Target Languages & UI Switch (`VI / EN`):** Freely enter target languages for incoming and outgoing chat, test translations with a built-in **Test Translate** button, and switch UI language between Vietnamese and English.
- **In-Game Hotkeys:**
  - `Enter`: Open the translator input box, translate, and send into game.
  - `Shift + Enter`: Bypass the tool and use native Warcraft III chat.

### Quick Start
1. Run `War3ChatTranslator.exe` (use **Windowed (Fullscreen) / Borderless** in Warcraft III for overlay visibility).
2. Open **AI Settings**, set your incoming/outgoing target languages, and configure **Gemini** and/or **AI Custom** (`/v1/chat/completions` endpoint, optional Bearer key, model name).
3. Click **Test Translate** to verify translation and fallback routing, then enable **Watch** on the **Chat** tab.

> **Note:** API keys are encrypted locally per Windows user via DPAPI (`ProtectedData`). Only use read-only memory reading in offline/custom games at your own discretion.

---

## Tiếng Việt

### Tổng quan
**War3 Chat Translator** đọc tin nhắn trực tiếp từ bộ nhớ tiến trình `Warcraft III.exe` (`ReadProcessMemory`, hoàn toàn chỉ đọc — không ghi bộ nhớ, không inject DLL) để dịch nhanh thay cho OCR chậm, đồng thời hỗ trợ nhập câu trả lời bằng tiếng mẹ đẻ rồi dịch và gửi thẳng vào game.

### Tính năng nổi bật
- **Đọc bộ nhớ chỉ đọc, độ trễ thấp:** Quét các kênh `[All]`, `[Allies]`, `[Team]`, `[Observers]`, `[Private]` mỗi `300 ms` bằng bộ đệm tái sử dụng và lọc byte thô.
- **Overlay trong game (chuột click xuyên qua):** HUD per-pixel alpha (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) không cướp focus hay cản chuột, hỗ trợ 2 chế độ:
  - **Cả khung:** Khung tối phong cách Warcraft viền vàng đồng.
  - **Chỉ text:** Nền trong suốt hoàn toàn, chỉ hiển thị chữ viền bóng tối nổi trên game.
- **2 nguồn AI & Fallback tự động 2 chiều:** Hỗ trợ **Gemini** và **AI Custom** (mọi API chuẩn OpenAI `/v1/chat/completions` như OpenAI, OpenRouter, Ollama…), tự động tải danh sách model và tự chuyển `Gemini ⇄ AI Custom` khi nguồn chính lỗi.
- **Tùy chọn ngôn ngữ dịch & giao diện `VI / EN`:** Nhập tự do ngôn ngữ đích cho chat đến và chat gửi đi, có nút **Test dịch** kiểm tra trực tiếp trong phần cài đặt, chuyển đổi nhanh giao diện Việt / Anh.
- **Phím tắt trong trận:**
  - `Enter`: Mở ô nhập của tool để dịch và gửi vào game.
  - `Shift + Enter`: Bỏ qua tool, chat trực tiếp bằng khung chat gốc.

### Hướng dẫn nhanh
1. Mở `War3ChatTranslator.exe` (khuyến nghị đặt game ở chế độ **Windowed (Fullscreen) / Borderless** để hiện Overlay).
2. Vào tab **Cài đặt AI**, nhập ngôn ngữ dịch mong muốn và cấu hình **Gemini** và/hoặc **AI Custom** (Endpoint chuẩn `/v1/chat/completions`, API Key nếu cần, tên Model).
3. Nhấn **Test dịch** để kiểm tra kết quả và fallback, sau đó bật **Theo dõi** ở tab **Dịch Chat**.

> **Lưu ý:** API key được mã hóa cục bộ theo tài khoản Windows bằng DPAPI (`ProtectedData`). Cân nhắc chỉ sử dụng đọc bộ nhớ ở chế độ offline / custom game.

---

## Donate / Ủng hộ

- Support the project / Ủng hộ tác giả: **[https://theloi.io.vn/pay](https://theloi.io.vn/pay)**

---

## Build & Test (.NET 8 Windows x64)

```powershell
dotnet test War3ChatTranslator.Tests\War3ChatTranslator.Tests.csproj -c Release
dotnet publish War3ChatTranslator\War3ChatTranslator.csproj -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64
```
