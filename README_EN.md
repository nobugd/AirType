# AirType: voice typing from your phone to your PC

[![中文](https://img.shields.io/badge/语言-中文-brightgreen)](README.md) [![English](https://img.shields.io/badge/Language-English-blue)](README_EN.md)

**Turn your phone into the microphone for your Windows PC.** Scan the QR code to open the phone input page, dictate with your phone keyboard's built-in voice input, and the text is sent to the cursor in your active Windows application. It is handy for dictating AI prompts, capturing meeting notes, describing code changes, or quietly saying what you want to write in an open office.

No phone app to install. No PC microphone needed. Your PC's keyboard input method does not need voice support. Both devices only need to be on the same Wi-Fi, and your text never passes through an external server.

![AirType desktop: QR pairing and the full-text card for a recent send](docs/images/desktop-apple.png)
![AirType lounging cat floating ball and its context menu](docs/images/context-menu.png)

| Phone: dictate, then send | Optional lounging-cat floating ball |
| --- | --- |
| <img src="docs/images/phone.png" width="260" alt="AirType mobile page: dictate on the phone and send to the PC"> | <img src="docs/images/pet-cat.png" width="92" alt="AirType lounging-cat floating ball"> |

> The network address, QR code, send history and sample text in these screenshots are demonstrations. The QR code points to the reserved domain `example.invalid` and does not connect to a real device.

## Why AirType

Voice input at a desktop usually means a specific input method, a PC microphone, or a full speech-recognition suite. AirType takes a different route:

- **Use the phone keyboard you already like.** Voice input, punctuation, suggestions and mixed Chinese/English dictation that already exist on iOS and Android keep working.
- **The PC only types the text.** Your phone turns speech into text first, sends it over the local network, and AirType enters it at the current focus.
- **Talk directly to AI.** Put the cursor in ChatGPT, Claude, Cursor, Codex or any chat box on the PC, dictate the question on your phone, then fine-tune with the keyboard after sending.
- **Works in an office.** Hold the phone near your mouth, or speak quietly: more natural and more private than talking at a desktop. Recognition accuracy depends on your phone keyboard, microphone and network, so glance at the text before sending.
- **Not tied to one PC input method.** Any Windows text box, Notepad, browser or editor that accepts keyboard text can receive what AirType sends.

## Interface and interaction

- **Brand and two themes:** a new origami-bird logo and the AirType wordmark. The title-bar theme button switches between Aurora glass and Apple minimal; the title bar, outer window frame, context menus and floating ball reskin together, and the choice is remembered.
- **Recent sends:** the right side of the desktop window keeps the 5 most recent sends as compact summaries. Hover a row or focus it with the keyboard to open a full-content card that wraps, scrolls and copies the original text when clicked.
- **Step-by-step help:** the help button opens a three-step guide and LAN privacy notes; close it with the button or `Esc`.
- **Main-window settings button:** a sliders icon button in the title bar opens the same quick menu under the button, with floating-ball appearance, close behavior, hide/show floating ball, copy pairing link, refresh QR and Exit. The button highlight resets automatically when the menu closes.
- **Phone page:** the phone page shares the new branding and light glass styling, makes room for the on-screen keyboard, and keeps focus and keyboard open while sending without reloading.
- **Enter to send:** press `Enter` to send to the PC (`Shift+Enter` inserts a newline; `Ctrl/Cmd+Enter` also sends). Enter used to confirm an IME candidate never sends. In live-sync mode Enter stays a newline so already-synced text is not sent twice.
- **Two phone modes:** the toggle below the text box switches between "Click to send" and "Live sync". Live sync incrementally mirrors insertions, deletions, edits and clearing from the phone to the currently focused PC input. When the PC input loses focus, syncing stops, the phone switches back to Click to send and clears its text box so stale content cannot be auto-filled into the next field.
- **Floating ball appearance:** in the full edition, "Floating ball appearance" (context menu or main-window settings button) offers five modes: glass orb, cat head, cream-white lounging cat, golden-shaded lounging cat and Lucky (blue-grey harness, animated full body). The Lite edition keeps only the cream-white lounging cat. See "Floating ball and pet guide" below for shapes, colors, animations and best-fit scenarios.
- **Switching pets and floating ball:** change the appearance from the main-window settings button, the floating-ball context menu or the tray icon menu. The change applies immediately and is remembered on the next launch.
- **Manual resizing:** "Floating ball size" in the context menu or main-window settings menu offers Grow/Shrink 10% plus Small (85%), Standard (100%), Default (120%), Large (150%) and Extra large (200%) presets. Hold `Ctrl` and scroll over the floating ball or pet for continuous 8% steps. Size is limited to **80%–200%** with a **120%** default, applies to every appearance, is saved automatically and stays inside the current screen work area.
- **Hover bubble:** hovering the floating ball or cat shows a status bubble saying "轻语 AirType · 单击打开，拖动移动，右键更多" (click to open, drag to move, right-click for more). The bubble sizes itself to its text, prefers to sit above the icon, and wraps long messages.
- **Edge docking:** drag the floating ball to any screen edge and it eases out of the way while keeping a hover strip; approaching it smoothly reveals it again, and dragging it away keeps it on screen.
- **Context menus:** rounded glass menus that switch between pale ice-blue glass for Aurora and crisp white minimal for Apple; hairline separators, hover highlights, a concentric rounded inner stroke, red exit items and checked appearance/settings submenus. Submenus switch directly on hover and collapse automatically when the pointer leaves the menu area or the window loses focus.
- **Close behavior:** the close button minimizes to the tray by default. Change it to "Exit program" under "Settings" in the context menu; the choice is remembered.
- **Window finish:** the main window is one continuous rounded glass surface with no nested inner frame; its outer edge is supersampled 4× and antialiased per pixel, with high-DPI multi-monitor scaling.

## Floating ball and pet guide

The floating ball is a set of switchable desktop companions, not one fixed icon. Open **Floating ball appearance** from the main-window settings button, by right-clicking the floating ball or cat, or from the tray icon menu. The choice is saved automatically and does not require a restart.

### All five appearances

| Glass orb | Cat head | Lounging cat · cream-white | Lounging cat · golden shaded | Lucky · blue-grey harness |
| :---: | :---: | :---: | :---: | :---: |
| <img src="docs/images/pet-glass.png" width="104" alt="Glass orb appearance"> | <img src="docs/images/pet-cathead.png" width="104" alt="Cat head appearance"> | <img src="docs/images/pet-cream.png" width="128" alt="Cream-white lounging cat"> | <img src="docs/images/pet-gold.png" width="128" alt="Golden-shaded lounging cat"> | <img src="docs/images/pet-lucky.png" width="128" alt="Lucky cat in blue-grey harness"> |

| Appearance | Shape and color | Highlights | Best for |
| --- | --- | --- | --- |
| **Glass orb** | Translucent glass sphere with a highlight, rim refraction and a status dot | The lightest option; keeps the original glass look and edge docking | Long work sessions where the desktop should stay quiet |
| **Cat head** | Just the cat face, with no outer glass circle | Smaller silhouette; keeps click-to-open, drag, context menu and edge docking | Cat fans who do not need a large animated pet |
| **Lounging cat · cream-white (animated full body)** | Cream-white fur with soft orange-brown tabby markings, full-body lounging pose | Complete animation loop: blinking, looking around, raising a paw, yawning, sleeping and edge peeking | A calm desk companion that occasionally moves |
| **Lounging cat · golden shaded (animated full body)** | Golden-brown gradient coat with warmer ears, cheeks and back | Same animations and interactions as the cream-white cat, with a different coat | Warm-toned desktops, or rotating between the two cats |
| **Lucky · blue-grey harness (animated full body)** | A photo-inspired golden-brown round-faced cat wearing a blue-grey harness, driven by an 8×11 sprite atlas | Breathing, blinking, directional drag running, hover waving, jumping, drowsiness, eyes-closed sleeping and edge peeking, with 16 look directions | A more realistic cat with a richer action set |

### What the lounging cats do

Both coats share the same animation and interaction cycle, timed in real time:

- **Idle, blinking and looking around:** the cat rests, with occasional blinks, glances left/right and a gentle paw raise.
- **Yawning:** around 10 seconds into the cycle it transitions naturally into a yawn.
- **Sleeping:** around 12.5 seconds it lies down, switches between breathing frames, and two staggered `z` letters float above it.
- **Hover interaction:** moving the pointer over the cat wakes it and triggers a looping paw wave; moving away lowers the paw, pauses, and then restarts the idle cycle.
- **Press and drag:** while dragging, the cat holds a raised-paw pose instead of running other animations; releasing near a screen edge docks it smoothly.
- **Edge peeking:** after tucking away, the cat peeks out at random every 3.8–7.6 seconds. The left/right edges show a side profile; the top/bottom edges show a front view. It perks its ears, tilts its head and bounces back before retreating.
- **Status bubble:** hovering the floating ball or cat shows the hint bubble; errors use a red status dot, and long messages wrap automatically.

### What Lucky (blue-grey harness) does

<img src="docs/images/lucky-pet.png" width="96" alt="Lucky: golden-brown round-faced cat in a blue-grey harness">

Lucky uses the new 8×11 atlas standard, with a more realistic and varied action set:

- **Idle breathing:** a 6-frame loop with subtle breathing, blinking and weight shifts.
- **16 look directions:** rows 9 and 10 provide 16 directions (22.5° per frame), cycling through glances while idle.
- **Hover wave and press pose:** the pointer triggers a 4-frame wave; holding shows the jumping anticipation pose.
- **Directional drag running:** dragging plays the 8-frame right or left running loop according to pointer motion.
- **Drowsy and sleeping:** around 10 seconds it enters the waiting/drowsy loop; around 12.5 seconds it closes its eyes and sleeps with staggered `z` letters.
- **Edge peeking:** side profiles appear on left/right edges and a front view on top/bottom edges, with ear perks, head tilts and spring-back.
- **Asset standard:** atlas dimensions, row definitions, metadata and integration steps live in the [pet asset specification](docs/PET_ASSET_SPEC.md).

### Glass orb and cat head

- **Glass orb:** translucent glass shell with rim highlight and layered soft shadows; a green or red status dot indicates service state.
- **Cat head:** draws only the cat face without the outer glass circle, for a more compact presence.
- Every appearance can still be dragged to any screen edge to tuck away, revealed by hovering, clicked to reopen the main window and right-clicked for the menu. If you hide the floating ball, show it again from the main-window settings button or the tray menu.

## Two editions: Full and Lite

| Edition | Executable | Release asset | Floating appearances and resources |
| --- | --- | --- | --- |
| **Full** | `AirType.exe` | `AirType-v1.0.1-win-x64.zip` | All five appearances: glass orb, cat head, cream-white lounging cat, golden-shaded lounging cat and Lucky (all sprites plus the 8×11 atlas) |
| **Lite** | `AirType-Lite.exe` | `AirType-Lite-v1.0.1-win-x64.zip` | Only the **cream-white lounging cat (animated full body)**; no glass orb, cat head, golden cat or Lucky switcher, no golden-cat sprites or Lucky atlas in the binary, and the "Floating ball appearance" menu is hidden. Themes, phone click-send/live-sync, Enter-to-send, resizing, tray and all other features match the Full edition |

> Lite ignores any saved appearance preference from Full and always starts as the cream-white cat. Both editions can be kept on the same PC. Approximate size: Lite 1 MB, Full 5 MB.

## Download and launch

The repository's `dist/` contains both `AirType.exe` (Full) and `AirType-Lite.exe` (Lite); you can also download the matching package from the [latest Windows release](https://github.com/nobugd/AirType/releases/latest):

- Full: `AirType-v1.0.1-win-x64.zip` → run `AirType.exe`
- Lite: `AirType-Lite-v1.0.1-win-x64.zip` → run `AirType-Lite.exe` (cream-white cat only)

1. Download the repository, or use **Code → Download ZIP** at the top right of the page.
2. Unzip it and run `dist\AirType.exe` (Full) or `dist\AirType-Lite.exe` (Lite).
3. If Windows Firewall asks on first launch, allow AirType on **Private networks**.
4. Scan the QR code on the left of the window with your phone, and open the input page in your phone browser.

Or from a terminal:

```powershell
git clone https://github.com/nobugd/AirType.git
cd AirType
Start-Process .\dist\AirType.exe          # Full
Start-Process .\dist\AirType-Lite.exe     # Lite (cream-white cat only)
```

Requires Windows 10 / 11 (x64) and the Microsoft Edge WebView2 Runtime (usually already present on Windows 11). `dist/` also contains the QRCoder and WebView2 components the app needs at runtime.

## How to use

1. **Connect the PC and phone to the same Wi-Fi.** Cellular data alone is not enough.
2. **Scan the QR code in the PC window.** The top of the phone page shows that it is connected.
3. **Click the place on the PC where the text should go.** For example, the cursor in an AI chat box, an editor or Notepad.
4. **Tap the phone text box to raise the keyboard, then tap the microphone key.** Speak, then check what was recognized.
5. **Tap "Send to PC" or press Enter.** The text appears at the cursor you selected a moment ago; use `Shift+Enter` for a line break.

Tips:

- Long-press the phone text box to edit before sending, which is useful for rewording a whole question.
- To see text appear on the PC while speaking: switch the mode button under the phone text box to "Live sync", click the target input on the PC, then start dictating or typing. Edits, deletions and clearing on the phone are mirrored incrementally. Tap "Stop live sync" or switch back to "Click to send" to end it.
- Live sync watches the PC input focus: clicking another PC input, the desktop or another window stops syncing automatically, clears the phone text box and returns to "Click to send", so the previous paragraph never leaks into a new field.
- Tap "Refresh" under the QR code to make the old link stop working immediately. Do not share a QR code or link that contains the pairing token.
- With several network adapters, click the network address at the bottom left to switch, or copy the full pairing link.
- The minimize button moves the window to the tray while the service and floating ball keep running; click the floating ball or cat to bring the window back.
- Hover a recent send to read the full-content card; click the card to copy that message.
- Drag the floating ball to a screen edge and it eases away when the pointer leaves; hover the exposed edge to reveal it smoothly, and drag it away to keep it on screen.
- Right-click the floating ball or cat to change its appearance, open Settings or exit; the main-window settings button opens the same quick menu.
- To switch pets quickly, click the main-window settings button → "Floating ball appearance" and choose the glass orb, cat head, cream-white lounging cat, golden-shaded lounging cat or Lucky.
- To make the pet bigger or smaller, right-click it → "Floating ball size" and pick a preset, or hold `Ctrl` and scroll the mouse wheel over it. The range is 80%–200%, with a 120% default.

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

- AirType does not record or upload audio, and does not request the PC microphone.
- Speech recognition is provided by the phone keyboard or input method; only the recognized text is sent to the PC.
- The desktop app uses a .NET Framework 4.8 WinForms shell with a WebView2 interface; the phone page, floating-ball sprites and dependencies are embedded or shipped with the program.
- The local service uses port `45873` by default and automatically tries the next available port if it is taken.

## Privacy and networking

- **Local network only.** Sent text goes only to the local HTTP service on your PC. No external account or cloud service is involved.
- **Random token.** Every pairing link carries a random token; refreshing the QR code invalidates the old one.
- **HTTP, not HTTPS.** Use it only on trusted home or office Wi-Fi, never on untrusted public networks, and do not expose the QR code or link.
- Recent send history lives only while the program is running; screenshots and issue reports do not contain real records.
- How your phone keyboard processes speech depends on your phone and its input method; check that system's privacy settings.

## FAQ

### Can AirType do voice input when the PC has no microphone?

Yes. The PC microphone is not needed: the phone keyboard recognizes speech, and the PC only receives and types text.

### Do I need to install a phone app?

No. Scan the QR code and use the local page in your phone browser.

### Why did no text appear on the PC?

Usually the PC focus is not in an editable field. Click the target input box on the PC first, then tap "Send to PC" on the phone. If the focus is still inside the AirType window, click another program first. Some windows running as administrator are isolated by Windows privileges, so a normal-privilege AirType may not be able to type into them.

### The phone cannot open the page in the QR code?

Make sure the phone and PC are on the same network and that AirType is allowed through the Private-network firewall. If the PC has several networks, click the network address at the bottom left of the window, then scan again.

### Can I change the floating ball to a cat? Which pets are available?

Yes. The main-window settings button, the floating-ball context menu and the tray icon menu all expose "Floating ball appearance" with five choices:

- Glass orb: a translucent glass sphere, the lightest option.
- Cat head: just the cat face, with no outer glass circle.
- Lounging cat · cream-white (animated full body): blinking, looking around, yawning, sleeping and edge peek animations.
- Lounging cat · golden shaded (animated full body): the same actions with a warmer golden-brown coat.
- Lucky · blue-grey harness (animated full body): a photo-inspired golden-brown round-faced cat with idle breathing, 16 look directions, waving, left/right running while dragged, drowsiness, sleeping and edge peeking.

The selection applies immediately and is saved. See "Floating ball and pet guide" above for every action and interaction.

### How do I use "Live sync" on the phone? Does it mirror deletions and edits?

Yes. Switch the mode button under the phone text box to "Live sync", click the target input on the PC first, then dictate, type, delete, edit or clear on the phone. Changes are mirrored incrementally: deletions send backspaces, mid-text edits delete the changed tail and retype it, and clearing removes the corresponding PC text.

A heartbeat checks every ~1 second that the PC input still has focus. As soon as focus moves to another input, the desktop or another window, live sync stops immediately, the phone switches back to "Click to send" and clears its text box so old content is not auto-filled into the next field. Text already typed on the PC stays in place. You can also end manually with "Stop live sync" or the mode button; manual stop keeps the phone text.

### Can the floating ball or pet be resized? What are the limits?

Yes. "Floating ball size" in the context menu or main-window settings menu offers "Grow 10%", "Shrink 10%" and 85% / 100% / 120% / 150% / 200% presets. While hovering the floating ball or pet, hold `Ctrl` and scroll the mouse wheel to adjust in 8% steps. The size is clamped to **80%–200%**, defaults to **120%**, applies to all appearances, persists across launches and stays inside the current screen work area.

### Does the settings button in the main window open the same menu?

Yes. Clicking the title-bar settings button opens the same quick menu under the button, with copy pairing link, refresh QR, floating-ball appearance, Settings, hide/show floating ball and Exit. Its highlight clears when the menu closes.

### Is it good for dictating AI prompts?

Yes. Place the cursor in the AI chat box, dictate the request on your phone, check and extend it, then send. You can ask the AI to organize requirements, ask follow-up questions, write code or discuss options without switching to a desktop voice mode each time.

### Is there a length limit?

One message is limited to 10,000 characters. Chinese, English, punctuation and line breaks all transfer; the PC-side app handles them like ordinary keyboard input at the cursor.

## Build from source

Requires Windows 10 / 11 (x64), the `csc.exe` shipped with .NET Framework 4.8, and the reference assemblies in `lib/WebView2/`. Quit any running AirType instance, then run this from the project root:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1                 # build both editions
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Full   # Full only
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Lite   # Lite only
```

This produces `dist\AirType.exe` (Full), `dist\AirType-Lite.exe` (Lite, compiled with `LITE` and embedding only the cream-white `cat-*.png` sprites) plus the runtime dependencies. See the [pet asset specification](docs/PET_ASSET_SPEC.md) for the atlas format, animation rows and acceptance checklist when adding a new pet. Source and resources:

```text
src/PhoneInput/
├─ web/                 Desktop WebView2 interface (including settings menu, theme/shadows scripts)
├─ mobile/              Phone input page (embedded into the exe at build time)
├─ sprites/             Lounging-cat sprites (cream-white and golden-shaded) plus lucky-atlas.png
├─ MainForm.cs          Desktop shell, service, themes and tray
├─ FloatingBallForm.cs  Glass orb / cat head / lounging cat / Lucky and edge animations
├─ FloatingBubbleForm.cs Hover status bubble above the icon
├─ WindowRim.cs         Antialiased outer frame and continuous corners
├─ LocalHttpServer.cs   LAN HTTP service and token checks
└─ TextInjector.cs      Windows keyboard input
src/PhoneInput/corners.js  Continuous corner path shared by desktop and phone
assets/app.ico             App, taskbar and tray icon
docs/images/               README screenshots
dist/                      Ready-to-run release files
```

## Known limits

- Native Windows dialogs, the lock screen, some administrator-level windows and exclusive full-screen games may reject simulated keyboard input from a normal-privilege app.
- Language, punctuation, autocorrection and sentence breaks in phone dictation are controlled by the phone input method; AirType does not store or change those preferences.
- Long text is sent as text in one go rather than replaying an edit history per key; for character-by-character entry or shortcuts, use the desktop input method.
- The phone side focuses on composing and sending, not file management or a full chat app.

## Third-party components

- [QRCoder](https://github.com/codebude/QRCoder): QR code generation; see `QRCoder.LICENSE.txt`.
- Microsoft Edge WebView2: desktop interface runtime; component licenses are in `dist/WebView2.LICENSE.txt` and `lib/WebView2/LICENSE.txt`.
