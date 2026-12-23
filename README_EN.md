# PhoneInput (轻打): voice typing from your phone to your PC

[![中文](https://img.shields.io/badge/语言-中文-brightgreen)](README.md) [![English](https://img.shields.io/badge/Language-English-blue)](README_EN.md)

**Turn your phone into the microphone for your Windows PC.** Scan the QR code to open the phone input page, dictate with your phone keyboard's built-in voice input, and the text is sent to the cursor in your active Windows application. It is handy for dictating AI prompts, capturing meeting notes, describing code changes, or quietly saying what you want to write in an open office.

No phone app to install. No PC microphone needed. Your PC's keyboard input method does not need voice support. Both devices only need to be on the same Wi-Fi, and your text never passes through an external server.

![PhoneInput desktop: QR pairing and recent sends, with full text on hover](docs/images/desktop.png)
![PhoneInput context menu: dark rounded glass, hover highlight, hairline separators and a muted red exit item](docs/images/menu.png)

| Phone: dictate, then send | Optional cat floating ball |
| --- | --- |
| <img src="docs/images/phone.png" width="260" alt="PhoneInput mobile page: dictate on the phone and send to the PC"> | <img src="docs/images/cat-ball.png" width="62" alt="PhoneInput's cat floating ball appearance"> |

> The network address, QR code, send history and sample text in these screenshots are demonstrations. The QR code points to the reserved domain `example.invalid` and does not connect to a real device.

## Why PhoneInput

Voice input at a desktop usually means a specific input method, a PC microphone, or a full speech-recognition suite. PhoneInput takes a different route:

- **Use the phone keyboard you already like.** Voice input, punctuation, suggestions and mixed Chinese/English dictation that already exist on iOS and Android keep working.
- **The PC only types the text.** Your phone turns speech into text first, sends it over the local network, and PhoneInput enters it at the current focus.
- **Talk directly to AI.** Put the cursor in ChatGPT, Claude, Cursor, Codex or any chat box on the PC, dictate the question on your phone, then fine-tune with the keyboard after sending.
- **Works in an office.** Hold the phone near your mouth, or speak quietly: more natural and more private than talking at a desktop. Recognition accuracy depends on your phone keyboard, microphone and network, so glance at the text before sending.
- **Not tied to one PC input method.** Any Windows text box, Notepad, browser or editor that accepts keyboard text can receive what PhoneInput sends.

## Interface

- Light frosted-glass interface with a unified corner center and continuous curvature transitions.
- On desktop, pairing and connection controls sit on the left, the 5 most recent sends on the right, and the network address can be switched at the bottom. Recent sends show a compact summary; hover a row or focus it with the keyboard to read the full text.
- The phone composer makes room for the keyboard, and keeps both focus and keyboard open while sending, without reloading the page.
- The close button minimizes to the tray by default. Change it to "Exit program" under "Settings" in the context menu; the choice is remembered.
- The floating ball eases itself away at any of the four screen edges and reveals smoothly on hover. Switch between the glass orb and the cat from "Floating ball appearance"; cat mode shows only the cat with no outer glass circle.
- Tray and floating-ball menus use a dark rounded glass surface with highlighted hover, lighter separators, and a muted red exit item.
- The main window is one continuous rounded glass surface with no nested inner frame; its outer edge is supersampled 4× and antialiased per pixel.
- High-DPI multi-monitor scaling and keyboard operation are supported.

## Download and launch

The repository already includes a runnable `dist/` folder. You can also download the [latest Windows package](https://github.com/nobugd/phone-input/releases/latest) (unzip, then run `PhoneInput.exe`):

1. Download the repository, or use **Code → Download ZIP** at the top right of the page.
2. Unzip it and run `dist\PhoneInput.exe`.
3. If Windows Firewall asks on first launch, allow PhoneInput on **Private networks**.
4. Scan the QR code on the left of the window with your phone, and open the input page in your phone browser.

Or from a terminal:

```powershell
git clone https://github.com/nobugd/phone-input.git
cd phone-input
Start-Process .\dist\PhoneInput.exe
```

Requires Windows 10 / 11 (x64) and the Microsoft Edge WebView2 Runtime (usually already present on Windows 11). `dist/` also contains the QRCoder and WebView2 components the app needs at runtime.

## How to use

1. **Connect the PC and phone to the same Wi-Fi.** Cellular data alone is not enough.
2. **Scan the QR code in the PC window.** The top of the phone page shows that it is connected.
3. **Click the place on the PC where the text should go.** For example, the cursor in an AI chat box, an editor or Notepad.
4. **Tap the phone text box to raise the keyboard, then tap the microphone key.** Speak, then check what was recognized.
5. **Tap "Send to PC".** The text appears at the cursor you selected a moment ago.

Tips:

- Long-press the phone text box to edit before sending, which is useful for rewording a whole question.
- Tap "Refresh" under the QR code to make the old link stop working immediately. Do not share a QR code or link that contains the pairing token.
- With several network adapters, click the network address at the bottom left to switch, or copy the full pairing link.
- The minimize button moves the window to the tray while the service and floating ball keep running; click the floating ball to bring the window back.
- Drag the floating ball to a screen edge and it tucks away when the pointer leaves; hover the exposed edge to bring it back, and drag it away to keep it on screen.

## How it works

```text
Phone keyboard voice input / typing
        ↓
Phone browser input page (LAN HTTP + random token)
        ↓
Local C# service on the PC
        ↓
Windows SendInput (Unicode text)
        ↓
Current cursor position on the PC
```

- PhoneInput does not record or upload audio, and does not request the PC microphone.
- Speech recognition is provided by the phone keyboard or input method; only the recognized text is sent to the PC.
- The desktop app uses a .NET Framework 4.8 WinForms shell with a WebView2 interface; the phone page and dependencies are embedded or shipped with the program.
- The local service uses port `45873` by default and automatically tries the next available port if it is taken.

## Privacy and networking

- **Local network only.** Sent text goes only to the local HTTP service on your PC. No external account or cloud service is involved.
- **Random token.** Every pairing link carries a random token; refreshing the QR code invalidates the old one.
- **HTTP, not HTTPS.** Use it only on trusted home or office Wi-Fi, never on untrusted public networks, and do not expose the QR code or link.
- Recent send history lives only while the program is running; screenshots and issue reports do not contain real records.
- How your phone keyboard processes speech depends on your phone and its input method; check that system's privacy settings.

## FAQ

### Can PhoneInput do voice input when the PC has no microphone?

Yes. The PC microphone is not needed: the phone keyboard recognizes speech, and the PC only receives and types text.

### Do I need to install a phone app?

No. Scan the QR code and use the local page in your phone browser.

### Why did no text appear on the PC?

Usually the PC focus is not in an editable field. Click the target input box on the PC first, then tap "Send to PC" on the phone. If the focus is still inside the PhoneInput window, click another program first. Some windows running as administrator are isolated by Windows privileges, so a normal-privilege PhoneInput may not be able to type into them.

### The phone cannot open the page in the QR code?

Make sure the phone and PC are on the same network and that PhoneInput is allowed through the Private-network firewall. If the PC has several networks, click the network address at the bottom left of the window, then scan again.

### Is it good for dictating AI prompts?

Yes. Place the cursor in the AI chat box, dictate the request on your phone, check and extend it, then send. You can ask the AI to organize requirements, ask follow-up questions, write code or discuss options without switching to a desktop voice mode each time.

### Is there a length limit?

One message is limited to 10,000 characters. Chinese, English, punctuation and line breaks all transfer; the PC-side app handles them like ordinary keyboard input at the cursor.

## Build from source

Requires Windows 10 / 11 (x64), the `csc.exe` shipped with .NET Framework 4.8, and the reference assemblies in `lib/WebView2/`. Quit any running PhoneInput instance, then run this from the project root:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

This produces `dist\PhoneInput.exe` plus the dependency files it needs. Source and resources:

```text
src/PhoneInput/
├─ web/                 Desktop WebView2 interface
├─ mobile/              Phone input page (embedded into the exe at build time)
├─ MainForm.cs          Desktop shell, service and tray
├─ FloatingBallForm.cs  Glass orb / cat floating ball and edge tucking
├─ WindowRim.cs         Antialiased outer frame and continuous corners
├─ LocalHttpServer.cs   LAN HTTP service and token checks
└─ TextInjector.cs      Windows keyboard input
src/PhoneInput/corners.js  Continuous corner path shared by desktop and phone
assets/app.ico            App, taskbar and tray icon
docs/images/              README screenshots
dist/                     Ready-to-run release files
```

## Known limits

- Native Windows dialogs, the lock screen, some administrator-level windows and exclusive full-screen games may reject simulated keyboard input from a normal-privilege app.
- Language, punctuation, autocorrection and sentence breaks in phone dictation are controlled by the phone input method; PhoneInput does not store or change those preferences.
- Long text is sent as text in one go rather than replaying an edit history per key; for character-by-character entry or shortcuts, use the desktop input method.
- The phone side focuses on composing and sending, not file management or a full chat app.

## Third-party components

- [QRCoder](https://github.com/codebude/QRCoder): QR code generation; see `QRCoder.LICENSE.txt`.
- Microsoft Edge WebView2: desktop interface runtime; component licenses are in `dist/WebView2.LICENSE.txt` and `lib/WebView2/LICENSE.txt`.
