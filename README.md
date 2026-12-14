<p align="center">
  <img src="War3ChatTranslator/Assets/AppLogo.png" width="128" alt="War3 Chat Translator Logo" />
</p>

<h1 align="center">War3 Chat Translator — Direct Hook</h1>

<p align="center">
  Real-time chat translator and click-through in-game overlay for <strong>Warcraft III (Classic &amp; Reforged)</strong>.
</p>

<p align="center">
  <strong>English</strong> &nbsp;|&nbsp; <a href="README.vi.md">Tiếng Việt</a>
</p>

<p align="center">
  <a href="https://github.com/lowji194/war3-chat-translator-direct-hook/releases/latest">
    <img src="https://img.shields.io/github/v/release/lowji194/war3-chat-translator-direct-hook?label=Release&color=c89b3c&style=for-the-badge" alt="Latest Release" />
  </a>
  <a href="https://github.com/lowji194/war3-chat-translator-direct-hook/releases/download/v1.0.0/War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip">
    <img src="https://img.shields.io/badge/Download-v1.0.0%20Portable%20(win--x64)-2ea44f?style=for-the-badge" alt="Download v1.0.0 Portable" />
  </a>
  <img src="https://img.shields.io/badge/Platform-Windows%20x64%20%7C%20.NET%208-0078d4?style=for-the-badge" alt="Windows x64 .NET 8" />
</p>

---

## Overview

**War3 Chat Translator** reads in-game chat directly from `Warcraft III.exe` memory (`ReadProcessMemory`, read-only — no memory writes, no DLL injection) for low-latency translation without slow screen OCR, and sends your translated replies back into the game via fast Unicode clipboard paste (`Ctrl + V`) with automatic clipboard restoration.

## Key Features

- **Low-Latency Read-Only Memory Reader:** Scans `[All]`, `[Allies]`, `[Team]`, `[Observers]`, and `[Private]` chat lines every `300 ms` using reusable `1 MB` buffers and byte-level pre-filtering.
- **Click-Through In-Game Overlay:** Per-pixel alpha layered HUD (`WS_EX_TRANSPARENT | WS_EX_NOACTIVATE`) that displays messages clearly for `15 s`, smoothly fades out over `2.5 s`, and never steals focus or blocks mouse clicks:
  - **Boxed overlay:** Warcraft-inspired dark frame with antique-gold border.
  - **Text only:** Fully transparent background with crisp outlined player-colored text.
- **Dual AI & 2-Way Auto Fallback:** Supports **Google Gemini** and **AI Custom** (any OpenAI-compatible `/v1/chat/completions` endpoint such as OpenAI, OpenRouter, or local Ollama), featuring automatic model discovery and `Gemini ⇄ AI Custom` fallback on failure.
- **Fast `Ctrl + V` Chat Injection:** Preserves Vietnamese/Unicode accents, pastes instantly into Warcraft III chat, and restores your previous clipboard text afterward.
- **Self-Chat Exclusion & Compact Pin Mode:** Exclude your own player name(s) (including `#BattleTag` matching) plus automatic outgoing echo filtering, pin the tool to the bottom-right corner (`Always on top`), switch UI language (`VI / EN`), and verify settings anytime with **Test Translate**.

## In-Game Hotkeys

| Hotkey | Action |
| :--- | :--- |
| `Enter` | Open the translator input box, translate, and paste/send into Warcraft III |
| `Shift + Enter` | Bypass the translator and open native Warcraft III chat |
| `Esc` *(in translator input)* | Clear input and return focus to Warcraft III |

## Download

- **Latest Release Page:** [GitHub Releases (Latest)](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/latest) *(all versions: [Releases](https://github.com/lowji194/war3-chat-translator-direct-hook/releases))*
- **Direct Download (`v1.0.0` Portable `win-x64`):** [War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/download/v1.0.0/War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip)

## Quick Start

1. Download the portable archive from the [Latest Release](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/latest) ([direct zip `v1.0.0`](https://github.com/lowji194/war3-chat-translator-direct-hook/releases/download/v1.0.0/War3ChatTranslator-DirectHook-v1.0.0-win-x64.zip)), extract it, and run `War3ChatTranslator.exe` *(recommended: set Warcraft III display mode to **Windowed (Fullscreen) / Borderless** for overlay visibility)*.
2. Open the **AI Settings** tab, set your incoming/outgoing target languages and excluded player name(s), then configure **Gemini** and/or **AI Custom** (`/v1/chat/completions` endpoint, optional Bearer token, model).
3. Click **Test Translate** to verify routing and fallback, then enable **Watch** on the **Chat** tab.

> **Security & Notes:** API keys are stored locally encrypted per Windows user via DPAPI (`ProtectedData`). Read-only memory scanning should be used at your own discretion in offline/custom games. If an `enUS` Warcraft III client renders Chinese/Japanese/Korean text as blank or boxes, install a multi-language font pack such as `Nowar Sans` into `_retail_\Fonts` and set `Allow Local Files = 1`.

## Project Structure

- `War3ChatTranslator.Core`: Read-only memory scanner, keyboard hook, clipboard paste sender, AI routing & model discovery, DPAPI settings, and GDI+ overlay renderer.
- `War3ChatTranslator`: WinUI 3 desktop application (`.NET 8`, `win-x64`).
- `War3ChatTranslator.Tests`: xUnit test suite.

## Build & Test (.NET 8 Windows x64)

```powershell
dotnet test War3ChatTranslator.Tests\War3ChatTranslator.Tests.csproj -c Release
dotnet publish War3ChatTranslator\War3ChatTranslator.csproj -c Release -p:Platform=x64 -p:RuntimeIdentifier=win-x64
```

---

## Donate

<div align="center">
<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/header-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/header-light.svg?lang=en" alt="Support open source" width="100%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=banh-mi"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/banh-mi-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/banh-mi-light.svg?lang=en" alt="Treat a banh mi – 10,000 VND" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=ca-phe"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/ca-phe-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/ca-phe-light.svg?lang=en" alt="Buy a coffee – 25,000 VND" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=pho"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/pho-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/pho-light.svg?lang=en" alt="Treat a bowl of pho – 50,000 VND" width="48%"></picture></a>
<a href="https://theloi.io.vn/pay/?tier=bua-an"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/bua-an-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/bua-an-light.svg?lang=en" alt="Treat a nice meal – 100,000 VND" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/?tier=tuy-tam"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/tuy-tam-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/tuy-tam-light.svg?lang=en" alt="Custom support" width="48%"></picture></a>

<a href="https://theloi.io.vn/pay/"><picture><source media="(prefers-color-scheme: dark)" srcset="https://theloi.io.vn/pay/embed/footer-dark.svg?lang=en"><img src="https://theloi.io.vn/pay/embed/footer-light.svg?lang=en" alt="VietQR, PayPal and USDT" width="100%"></picture></a>
</div>
