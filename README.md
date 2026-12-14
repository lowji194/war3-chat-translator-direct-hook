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
- **Click-Through In-Game Overlay:** Per-pixel alpha layered HUD (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) that holds messages for 15s then fades out smoothly, never steals focus or blocks mouse clicks, with two modes:
  - **Boxed overlay:** Warcraft-inspired dark frame with gold border.
  - **Text only:** Fully transparent background with outlined colored text.
- **Dual AI & 2-Way Auto Fallback:** Supports **Google Gemini** and **AI Custom** (any OpenAI-compatible `/v1/chat/completions` endpoint such as OpenAI, OpenRouter, or local Ollama), with automatic model discovery and `Gemini ⇄ AI Custom` fallback.
- **Custom Target Languages & Self-Chat Exclusion (`VI / EN`):** Freely enter target languages for incoming and outgoing chat, exclude your own account/player name(s) so self-messages aren't re-translated, test translations with **Test Translate**, and switch UI language between Vietnamese and English.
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
- **Overlay trong game (chuột click xuyên qua):** HUD per-pixel alpha (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) giữ tin nhắn 15 giây rồi mờ dần, không cướp focus hay cản chuột, hỗ trợ 2 chế độ:
  - **Cả khung:** Khung tối phong cách Warcraft viền vàng đồng.
  - **Chỉ text:** Nền trong suốt hoàn toàn, chỉ hiển thị chữ viền bóng tối nổi trên game.
- **2 nguồn AI & Fallback tự động 2 chiều:** Hỗ trợ **Gemini** và **AI Custom** (mọi API chuẩn OpenAI `/v1/chat/completions` như OpenAI, OpenRouter, Ollama…), tự động tải danh sách model và tự chuyển `Gemini ⇄ AI Custom` khi nguồn chính lỗi.
- **Tùy chọn ngôn ngữ dịch, loại trừ tên bản thân & giao diện `VI / EN`:** Nhập tự do ngôn ngữ đích cho chat đến/đi, nhập tên tài khoản để không tự dịch lại tin nhắn của chính mình, có nút **Test dịch** và chuyển đổi giao diện Việt / Anh.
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

<details open>
<summary>English</summary>

<div align="center">
<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/header-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/header-light.svg?lang=en" alt="Support open source" width="100%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=banh-mi"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/banh-mi-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/banh-mi-light.svg?lang=en" alt="Treat a banh mi – 10,000 VND" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=ca-phe"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/ca-phe-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/ca-phe-light.svg?lang=en" alt="Buy a coffee – 25,000 VND" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=pho"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/pho-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/pho-light.svg?lang=en" alt="Treat a bowl of pho – 50,000 VND" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=bua-an"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/bua-an-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/bua-an-light.svg?lang=en" alt="Treat a nice meal – 100,000 VND" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=tuy-tam"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/tuy-tam-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/tuy-tam-light.svg?lang=en" alt="Custom support" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/footer-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/footer-light.svg?lang=en" alt="VietQR, PayPal and USDT" width="100%"></picture></a>
</div>

</details>

<details>
<summary>Tiếng Việt</summary>

<div align="center">
<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/header-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/header-light.svg?lang=vi" alt="Ủng hộ phát triển mã nguồn mở" width="100%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=banh-mi"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/banh-mi-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/banh-mi-light.svg?lang=vi" alt="Mời cái bánh mì – 10.000đ" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=ca-phe"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/ca-phe-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/ca-phe-light.svg?lang=vi" alt="Mời cốc cà phê – 25.000đ" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=pho"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/pho-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/pho-light.svg?lang=vi" alt="Mời bát phở – 50.000đ" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=bua-an"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/bua-an-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/bua-an-light.svg?lang=vi" alt="Mời bữa ăn ngon – 100.000đ" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=tuy-tam"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/tuy-tam-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/tuy-tam-light.svg?lang=vi" alt="Ủng hộ tùy tâm" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/footer-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/footer-light.svg?lang=vi" alt="VietQR, PayPal và USDT" width="100%"></picture></a>
</div>

</details>

---

## Build & Test (.NET 8 Windows x64)

```powershell
dotnet test War3ChatTranslator.Tests\War3ChatTranslator.Tests.csproj -c Release
dotnet publish War3ChatTranslator\War3ChatTranslator.csproj -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64
```
