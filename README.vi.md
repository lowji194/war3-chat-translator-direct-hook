<p align="center">
  <img src="War3ChatTranslator/Assets/AppLogo.png" width="128" alt="Logo War3 Chat Translator" />
</p>

<h1 align="center">War3 Chat Translator — Direct Hook</h1>

<p align="center">
  Công cụ dịch chat theo thời gian thực kèm overlay click-through trong game cho <strong>Warcraft III (Classic &amp; Reforged)</strong>.
</p>

<p align="center">
  <a href="README.md">English</a> &nbsp;|&nbsp; <strong>Tiếng Việt</strong>
</p>

<p align="center">
  <a href="https://github.com/lowji194/war3-chat-translator-direct-hook/releases/latest">
    <img src="https://img.shields.io/github/v/release/lowji194/war3-chat-translator-direct-hook?label=Release&color=c89b3c&style=for-the-badge" alt="Phiên bản mới nhất" />
  </a>
  <a href="https://github.com/lowji194/war3-chat-translator-direct-hook/releases/download/v1.0.0/War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip">
    <img src="https://img.shields.io/badge/T%E1%BA%A3i%20b%E1%BA%A3n%20ch%E1%BA%A1y-v1.0.0%20Portable%20(win--x64)-2ea44f?style=for-the-badge" alt="Tải v1.0.0 Portable" />
  </a>
  <img src="https://img.shields.io/badge/N%E1%BB%81n%20t%E1%BA%A3ng-Windows%20x64%20%7C%20.NET%208-0078d4?style=for-the-badge" alt="Windows x64 .NET 8" />
</p>

---

## Tổng quan

**War3 Chat Translator** đọc tin nhắn trực tiếp từ bộ nhớ tiến trình `Warcraft III.exe` (`ReadProcessMemory`, hoàn toàn chỉ đọc — không ghi bộ nhớ, không inject DLL) để dịch nhanh thay cho OCR chậm, và gửi câu trả lời đã dịch vào game bằng thao tác dán Clipboard Unicode tốc độ cao (`Ctrl + V`) có tự động khôi phục Clipboard cũ.

## Tính năng nổi bật

- **Đọc bộ nhớ chỉ đọc, độ trễ thấp:** Quét các kênh `[All]`, `[Allies]`, `[Team]`, `[Observers]`, `[Private]` mỗi `300 ms` bằng bộ đệm tái sử dụng `1 MB` và lọc byte thô.
- **Overlay trong game (chuột click xuyên qua):** HUD per-pixel alpha (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) giữ tin nhắn `15 giây` rồi mờ dần trong `2,5 giây`, không cướp focus hay cản chuột:
  - **Cả khung:** Khung tối phong cách Warcraft viền vàng đồng.
  - **Chỉ text:** Nền trong suốt hoàn toàn, chữ có viền đổ bóng mảnh nổi trực tiếp trên game.
- **2 nguồn AI & Fallback tự động 2 chiều:** Hỗ trợ **Google Gemini** và **AI Custom** (mọi API chuẩn OpenAI `/v1/chat/completions` như OpenAI, OpenRouter, Ollama…), tự động tải danh sách model và tự chuyển `Gemini ⇄ AI Custom` khi nguồn chính lỗi.
- **Gửi chat nhanh qua `Ctrl + V`:** Giữ nguyên dấu tiếng Việt/Unicode, dán tức thì vào ô chat Warcraft III và tự khôi phục lại nội dung văn bản Clipboard trước đó.
- **Loại trừ chat bản thân & Ghim góc:** Nhập tên tài khoản để không tự dịch lại tin nhắn của mình (hỗ trợ khớp cả `#BattleTag`), tự chặn dịch ngược tin vừa gửi từ tool, ghim cửa sổ xuống góc dưới bên phải (`Always on top`), chuyển đổi giao diện `VI / EN` và kiểm tra nhanh bằng nút **Test dịch**.

## Phím tắt trong trận

| Phím tắt | Chức năng |
| :--- | :--- |
| `Enter` | Mở ô nhập của tool, dịch và dán/gửi thẳng vào Warcraft III |
| `Shift + Enter` | Bỏ qua tool, mở khung chat gốc của Warcraft III |
| `Esc` *(tại ô nhập của tool)* | Xóa ô nhập và trả focus về Warcraft III |

## Tải bản phát hành

- **Trang Release mới nhất:** [GitHub Releases (Latest)](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/latest) *(xem mọi phiên bản: [Releases](https://github.com/lowji194/war3-chat-translator-direct-hook/releases))*
- **Tải trực tiếp (`v1.0.0` Portable `win-x64`):** [War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/download/v1.0.0/War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip)

## Hướng dẫn nhanh

1. Tải gói portable từ [Release mới nhất](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/latest) ([tải trực tiếp `v1.0.0` `.zip`](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/download/v1.0.0/War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip)), giải nén và mở `War3ChatTranslator.exe` *(khuyến nghị đặt game ở chế độ **Windowed (Fullscreen) / Borderless** để hiện Overlay)*.
2. Mở tab **Cài đặt AI**, thiết lập ngôn ngữ dịch đến/đi, tên tài khoản loại trừ, và cấu hình **Gemini** và/hoặc **AI Custom** (Endpoint `/v1/chat/completions`, API Key nếu cần, Model).
3. Nhấn **Test dịch** để kiểm tra kết nối và fallback, sau đó bật **Theo dõi** ở tab **Dịch Chat**.

> **Bảo mật & Lưu ý:** API key được mã hóa cục bộ theo tài khoản Windows qua DPAPI (`ProtectedData`). Nên dùng đọc bộ nhớ trong chế độ offline/custom game. Nếu bản Warcraft III `enUS` bị mất chữ Trung/Nhật/Hàn, hãy cài bộ font đa ngôn ngữ như `Nowar Sans` vào `_retail_\Fonts` và bật `Allow Local Files = 1`.

## Cấu trúc dự án

- `War3ChatTranslator.Core`: Bộ đọc bộ nhớ chỉ đọc, hook bàn phím, gửi chat qua Clipboard `Ctrl + V`, định tuyến AI & tự tải model, cấu hình DPAPI và renderer Overlay GDI+.
- `War3ChatTranslator`: Ứng dụng giao diện WinUI 3 (`.NET 8`, `win-x64`).
- `War3ChatTranslator.Tests`: Bộ kiểm thử đơn vị xUnit.

## Build & Kiểm thử (.NET 8 Windows x64)

```powershell
dotnet test War3ChatTranslator.Tests\War3ChatTranslator.Tests.csproj -c Release
dotnet publish War3ChatTranslator\War3ChatTranslator.csproj -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64
```

---

## Ủng hộ

<div align="center">
<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/header-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/header-light.svg?lang=vi" alt="Ủng hộ phát triển mã nguồn mở" width="100%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=banh-mi"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/banh-mi-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/banh-mi-light.svg?lang=vi" alt="Mời cái bánh mì – 10.000đ" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=ca-phe"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/ca-phe-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/ca-phe-light.svg?lang=vi" alt="Mời cốc cà phê – 25.000đ" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=pho"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/pho-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/pho-light.svg?lang=vi" alt="Mời bát phở – 50.000đ" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=bua-an"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/bua-an-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/bua-an-light.svg?lang=vi" alt="Mời bữa ăn ngon – 100.000đ" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=tuy-tam"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/tuy-tam-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/tuy-tam-light.svg?lang=vi" alt="Ủng hộ tùy tâm" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/footer-dark.svg?lang=vi"><img src="https://theloi.io.vn/pay/embed/footer-light.svg?lang=vi" alt="VietQR, PayPal và USDT" width="100%"></picture></a>
</div>
