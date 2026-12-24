<p align="center">
  <img src="docs/images/logo.png" width="88" alt="AirType paper-plane logo">
</p>

<h1 align="center">AirType</h1>

<h3 align="center">Turn your phone into a wireless voice keyboard for your Windows PC.</h3>

<p align="center">
  <a href="README.md"><img alt="README · 中文" src="https://img.shields.io/badge/README-%E4%B8%AD%E6%96%87-64748b?style=flat-square"></a>
  <a href="README_EN.md"><img alt="README · English" src="https://img.shields.io/badge/README-English-0a66ff?style=flat-square"></a>
  <a href="https://github.com/nobugd/AirType/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/nobugd/AirType?style=flat-square&label=release&color=16a36a"></a>
  <img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0a66ff?style=flat-square&logo=windows11&logoColor=white">
  <img alt="Full edition about 5 MB" src="https://img.shields.io/badge/size-~5%20MB-64748b?style=flat-square">
  <img alt="Local LAN only" src="https://img.shields.io/badge/LAN-local%20only-16a36a?style=flat-square">
</p>

<p align="center">
  <a href="https://github.com/nobugd/AirType/raw/main/docs/media/airtype-promo-x-16x9.mp4" title="Download the AirType promo film (44s, 1080p, with music)">
    <img src="docs/images/airtype-promo-x-16x9-preview.gif" alt="AirType promo film animated preview: turn your phone into a wireless voice keyboard for Windows (44s, click to download the 1080p film)" width="100%">
  </a>
</p>

<p align="center">
  <a href="https://github.com/nobugd/AirType/raw/main/docs/media/airtype-promo-x-16x9.mp4"><b>▶ Download the 1080p film</b></a><br>
  <sub>44s · with music · ~7 MB ｜ silent animated preview above, click the cover to download</sub>
</p>

AirType turns your phone into a **wireless voice keyboard for Windows**. Scan a QR code in your phone browser—no mobile app, no PC microphone, no cloud relay. Keep using your phone's built-in iOS / Android voice keyboard, punctuation and mixed Chinese-English dictation, and send text straight to the current cursor in any Windows app—ideal for AI prompts, notes or quiet office input.

<p align="center">
  <a href="#highlights">Highlights</a> ·
  <a href="#two-send-modes">Two Modes</a> ·
  <a href="#screenshots">Screenshots</a> ·
  <a href="#quick-start">Quick Start</a> ·
  <a href="#desktop-companions">Desktop Pets</a> ·
  <a href="#how-it-works-and-privacy">Privacy</a> ·
  <a href="#faq">FAQ</a> ·
  <a href="#build-from-source">Build</a>
</p>

---

## Highlights

| Capability | What it does for you |
| :--- | :--- |
| **📱 Phone voice straight to the PC cursor** | Keep the iOS / Android keyboard voice input, punctuation and mixed-language dictation you already use; works in any Windows editor, browser or AI chat box. |
| **⚡ Click-to-send + Live sync** | Edit first or stream as you speak; `Enter` submits and `Shift+Enter` line breaks stay intact. AirType checks that the PC focus is an editable input before sending. |
| **🔒 Local-only, privacy-friendly** | No audio recording, no text upload, no external servers; every pairing carries a random token, and refreshing the QR code invalidates old links immediately. |
| **🐱 5 desktop pets, 2 themes** | Glass orb, cat head, cream / golden lounging cats and Lucky; switch between Apple Minimal and Aurora Glass with one click. |

## Two Send Modes

| Mode | Best for | Send / Enter behavior |
| :--- | :--- | :--- |
| **Click-to-send** | Review and edit on the phone first | **Send to PC** injects text with no extra Enter; <kbd>Enter</kbd> injects text and presses Enter once on the PC to submit; line breaks from <kbd>Shift</kbd> + <kbd>Enter</kbd> stay intact in the PC input box. |
| **Live sync** | Long prompts and thinking out loud | Text and edits mirror incrementally to the PC; <kbd>Enter</kbd> submits only the already-synced text and clears the phone box without injecting it twice; switching focus on the PC stops sync and clears the phone box automatically. |

> [!TIP]
> Before sending, AirType verifies that the current PC focus is an **editable input field**. If it is not, nothing is typed and the text is **kept on your phone**—click the target input on the PC and send again.

## Screenshots

<p align="center">
  <img src="docs/images/desktop-apple.png" alt="AirType desktop app in the Apple Minimal theme" width="100%">
</p>

<p align="center"><sub><b>Apple Minimal theme</b> · desktop app with phone pairing and live input</sub></p>

| Phone: dictate & send / live sync | Desktop floating pet & quick menu |
| :---: | :---: |
| <img src="docs/images/phone.png" width="170" alt="AirType mobile input page"> | <img src="docs/images/context-menu.png" width="600" alt="AirType floating pet and context menu"> |

<p align="center"><sub>Network addresses, QR codes and entries in screenshots are demo data only.</sub></p>

## Quick Start

> [!IMPORTANT]
> **Requirements**: Windows 10 / 11 (x64) and Microsoft Edge WebView2 Runtime (preinstalled on Windows 11).

### 1 · Choose an edition

Download a zip from the [latest release](https://github.com/nobugd/AirType/releases/latest), or run the app directly from `dist/` in this repo:

| Edition | Executable | Size | What's inside |
| :--- | :--- | :---: | :--- |
| **Full** | `AirType.exe` | ~5 MB | All 5 floating appearances (glass orb, cat head, cream / golden lounging cats, Lucky) |
| **Lite** | `AirType-Lite.exe` | ~1 MB | **Cream lounging cat** only; the appearance switcher is hidden, every other feature is identical |

### 2 · Three steps to type

1. **Launch** — run `AirType.exe`; if Windows Firewall prompts on first launch, allow access on **Private networks**.
2. **Scan** — connect your phone to the same Wi-Fi, then scan the QR code with your camera to open the input page in your browser.
3. **Dictate & send** — click the target input on your PC first, then dictate with your phone keyboard:
    - Tap **Send to PC**: injects text only; line breaks from <kbd>Shift</kbd> + <kbd>Enter</kbd> are preserved;
    - Press <kbd>Enter</kbd>: injects text and presses Enter once on the PC to submit;
    - Press <kbd>Enter</kbd> in Live sync: submits the synced text and clears the phone box directly.

## Desktop Companions

Switch anytime via the title-bar **Settings** button, or right-click the **floating ball / tray icon → Floating ball appearance** (Lite is fixed to the cream lounging cat):

| Glass Orb | Cat Head | Lounging Cat · Cream | Lounging Cat · Golden | Lucky · Harness |
| :---: | :---: | :---: | :---: | :---: |
| <img src="docs/images/pet-glass.png" width="84" alt="Glass orb"> | <img src="docs/images/pet-cathead.png" width="84" alt="Cat head"> | <img src="docs/images/pet-cream.png" width="112" alt="Cream lounging cat"> | <img src="docs/images/pet-gold.png" width="112" alt="Golden lounging cat"> | <img src="docs/images/pet-lucky.png" width="112" alt="Lucky cat"> |
| Minimal frosted orb | Compact static cat face | Blink · yawn · nap · wave | Warm coat · full animation | 8×11 atlas · 16-dir look · run |

- **Controls**: click to open the main window; drag to any screen edge to dock and peek out; <kbd>Ctrl</kbd> + <kbd>scroll</kbd> to resize (80%–200%, default 120%).
- **Themes**: starts in **Apple Minimal**; switch to **Aurora Glass** from the title bar—window chrome, context menus and bubbles update together and the choice is remembered.
- **Custom pets**: see the [pet asset specification](docs/PET_ASSET_SPEC.md) for the sprite atlas format.

## How It Works and Privacy

```mermaid
flowchart LR
    A["Phone keyboard<br>voice · typing"] -->|"Same Wi-Fi · LAN HTTP<br>random token check"| B["Local C# server"]
    B --> C["Windows SendInput"]
    C --> D["Active PC cursor"]
    classDef device fill:#eaf3ff,stroke:#0a66ff,stroke-width:1.5px,color:#0b1220
    classDef core fill:#0a66ff,stroke:#0754d6,stroke-width:1.5px,color:#ffffff
    class A,D device
    class B,C core
```

- **No audio recording**: voice recognition and punctuation happen in your phone keyboard; AirType only receives finished text.
- **No upload**: there is no external server; text travels only between your PC and the phone on the same Wi-Fi.
- **Random token**: each connection gets its own token, and refreshing the QR code invalidates old links immediately.
- **Scope**: requests are accepted only on the local network; each send is capped at 10,000 characters.

> [!WARNING]
> LAN traffic uses plain HTTP. Use AirType only on trusted home or office Wi-Fi, and never share your pairing link or expose it to a public network.

## FAQ

<details>
<summary><b>Why didn't the text appear on my PC?</b></summary>

Click the target input field on your PC first (not inside the AirType window) and send again. AirType checks whether the current focus is an editable input before sending; if not, the text is kept on your phone. Windows also blocks normal-privilege apps from injecting input into elevated (Administrator) windows.
</details>

<details>
<summary><b>My phone can't open the QR page</b></summary>

1. Make sure both devices are on the **same Wi-Fi** (turn off cellular data).
2. Allow AirType through Windows Firewall on **Private networks**.
3. If your PC has multiple adapters, click the network address at the bottom-left to switch and scan again.
</details>

<details>
<summary><b>Can Live sync type into the wrong window?</b></summary>

No. Live sync monitors PC focus continuously; clicking another input or window stops syncing, clears the phone box and switches back to Click-to-send. The focus check before sending also prevents text from being sent into non-input areas.
</details>

<details>
<summary><b>Do I need a PC microphone or a mobile app?</b></summary>

Neither. Your phone browser opens the input page from a QR scan, and voice input is handled by your phone's built-in keyboard; the PC only needs to be on the same Wi-Fi.
</details>

<details>
<summary><b>How do I move or resize the pet, or switch themes?</b></summary>

Click the pet to open the main window, drag it to any screen edge to dock and peek out, and use <kbd>Ctrl</kbd> + <kbd>scroll</kbd> to resize between 80% and 200%. Switch themes from the title bar, and change the pet via Settings or by right-clicking the floating ball / tray icon (Lite is fixed to the cream lounging cat).
</details>

## Build from Source

Requires only Windows 10/11 (x64) and the built-in .NET Framework 4.8 `csc.exe`—no extra SDK needed. Exit any running AirType instance first:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1                 # Full + Lite
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Full   # Full only → dist\AirType.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Lite   # Lite only → dist\AirType-Lite.exe
```

## Third-Party Components

| Component | License file |
| :--- | :--- |
| [QRCoder](https://github.com/codebude/QRCoder) | `QRCoder.LICENSE.txt` |
| Microsoft Edge WebView2 | `lib/WebView2/LICENSE.txt` |

---

<p align="center">
  <sub>If AirType makes your input a little lighter, consider a ⭐ Star—or share the film with someone still typing prompts by hand.</sub>
</p>

<p align="center">
  <a href="https://github.com/nobugd/AirType/releases/latest">Download latest</a> ·
  <a href="https://github.com/nobugd/AirType/issues">Report an issue</a> ·
  <a href="README.md">中文 README</a>
</p>
