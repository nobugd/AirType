# AirType

[![中文](https://img.shields.io/badge/语言-中文-brightgreen)](README.md) [![English](https://img.shields.io/badge/Language-English-blue)](README_EN.md) [![Release](https://img.shields.io/github/v/release/nobugd/AirType?label=Windows%20Release)](https://github.com/nobugd/AirType/releases/latest)

**Turn your phone into a wireless voice keyboard for your Windows PC.**  
Scan a QR code in your phone browser—no mobile app, no PC microphone, no cloud relay. Dictate with your phone's built-in voice keyboard and send text straight to your PC cursor over local Wi-Fi.

![AirType desktop interface](docs/images/desktop-apple.png)

| Phone: dictate & send / live sync | Desktop floating pet & quick menu |
| :---: | :---: |
| <img src="docs/images/phone.png" width="260" alt="AirType mobile input page"> | <img src="docs/images/context-menu.png" width="280" alt="AirType floating pet and context menu"> |

> Network addresses, QR codes and sample entries shown in screenshots are for demonstration only.

---

## Highlights

- **Phone voice straight to PC cursor**: Keep using the iOS/Android voice keyboard you already love—works in any Windows editor, browser or AI chat box.
- **Click-to-send & Live sync**: Review and hit `Enter` to type the text and press Enter once on the PC to submit (`Shift+Enter` inserts line breaks, so multiline text lands intact in the PC input box); tapping **Send to PC** only types the text without an extra Enter. Or toggle **Live sync** to mirror dictation and edits in real time: pressing `Enter` there submits the already-synced text and clears the phone box instead of injecting the text a second time. Moving focus on the PC automatically stops syncing and clears the phone box so text never leaks into another field.
- **Two synchronized themes**: Starts in **Apple Minimal**; switch to **Aurora Glass** from the title bar and the window chrome, context menus and bubbles update together.
- **Interactive desktop pets**: 5 switchable appearances with edge docking, peek-out animations and `Ctrl + scroll` resizing (80%–200%, default 120%).
- **Local-only & private**: No audio recording, no external servers. Every pairing URL includes a random token; refreshing the QR code invalidates old links immediately.

---

## Quick Start

> Requirements: Windows 10 / 11 (x64) and Microsoft Edge WebView2 Runtime (preinstalled on Windows 11).

### 1. Download

Grab a zip from the [latest release](https://github.com/nobugd/AirType/releases/latest) or run directly from `dist/`:

| Edition | Executable | Size | Notes |
| :--- | :--- | :---: | :--- |
| **Full** | `AirType.exe` | ~5 MB | Includes all 5 floating appearances (Glass orb, Cat head, Cream/Golden lounging cats, Lucky) |
| **Lite** | `AirType-Lite.exe` | ~1 MB | Cream-white lounging cat only (appearance switcher hidden); all other features identical |

### 2. Three steps to type

1. **Launch** `AirType.exe` (allow access on **Private networks** if Windows Firewall prompts).
2. **Scan** the QR code on your phone over the same Wi-Fi.
3. **Dictate & send**: Click the target input box on your PC, dictate on your phone keyboard, and tap **Send to PC** (injects text only, preserving line breaks from `Shift+Enter`) or press `Enter` (injects text and presses Enter once on the PC to submit). In Live sync mode, `Enter` submits the already-synced text and clears the phone input box.

---

## Desktop Companions

Switch anytime via the title-bar **Settings button**, or right-click the **floating ball / tray icon → Floating ball appearance** (Lite always uses the cream-white cat):

| Glass Orb | Cat Head | Lounging Cat · Cream | Lounging Cat · Golden | Lucky · Harness |
| :---: | :---: | :---: | :---: | :---: |
| <img src="docs/images/pet-glass.png" width="92" alt="Glass orb"> | <img src="docs/images/pet-cathead.png" width="92" alt="Cat head"> | <img src="docs/images/pet-cream.png" width="116" alt="Cream lounging cat"> | <img src="docs/images/pet-gold.png" width="116" alt="Golden lounging cat"> | <img src="docs/images/pet-lucky.png" width="116" alt="Lucky cat"> |
| Minimal frosted orb | Compact cat face | Blink · yawn · nap · wave | Warm coat · full animation | 8×11 atlas · 16-dir look · run |

- **Controls**: Click to open the main window, drag to any screen edge to dock and peek out, `Ctrl + scroll` to resize.
- **Custom pets**: See the [pet asset specification](docs/PET_ASSET_SPEC.md) for the sprite atlas format.

---

## FAQ

<details>
<summary><b>Why didn't the text appear on my PC?</b></summary>

Click an editable input field on your PC first (not inside the AirType window). Windows also blocks normal-privilege apps from injecting input into elevated (Administrator) windows.
</details>

<details>
<summary><b>Phone can't open the QR page?</b></summary>

1. Ensure both devices are on the **same Wi-Fi** (not cellular data).
2. Allow AirType through Windows Firewall on **Private networks**.
3. If your PC has multiple adapters, click the network address at the bottom-left to switch and rescan.
</details>

<details>
<summary><b>Can Live sync accidentally type into another window?</b></summary>

No. Live sync monitors PC focus; clicking another input or window stops syncing immediately, clears the phone text box, and switches back to Click-to-send.
</details>

<details>
<summary><b>How it works & privacy</b></summary>

```text
Phone keyboard dictation/typing → LAN HTTP (random token) → Local C# server → Windows SendInput → PC cursor
```

AirType never records audio or contacts external servers. Because LAN traffic uses HTTP, use it only on trusted home or office Wi-Fi and avoid sharing pairing links (max 10,000 chars per send).
</details>

---

## Build from Source

Requires only Windows 10/11 (x64) and the built-in .NET Framework 4.8 `csc.exe`—no extra SDK needed. Exit any running instance first:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1                 # Build Full + Lite
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Full   # Full only (dist\AirType.exe)
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Lite   # Lite only (dist\AirType-Lite.exe)
```

## Third-Party Components

- [QRCoder](https://github.com/codebude/QRCoder) (`QRCoder.LICENSE.txt`)
- Microsoft Edge WebView2 (`lib/WebView2/LICENSE.txt`)
