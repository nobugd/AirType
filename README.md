<p align="center">
  <img src="docs/images/logo.png" width="88" alt="轻语 AirType 纸飞机标志">
</p>

<h1 align="center">轻语 AirType</h1>

<h3 align="center">把手机变成 Windows 电脑的无线语音键盘。</h3>

<p align="center">
  <a href="README.md"><img alt="中文" src="https://img.shields.io/badge/%E8%AF%AD%E8%A8%80-%E4%B8%AD%E6%96%87-brightgreen?style=flat-square"></a>
  <a href="README_EN.md"><img alt="English" src="https://img.shields.io/badge/Language-English-blue?style=flat-square"></a>
  <a href="https://github.com/nobugd/AirType/releases/latest"><img alt="Latest release" src="https://img.shields.io/github/v/release/nobugd/AirType?style=flat-square&label=release&color=16a36a"></a>
  <img alt="Windows 10 / 11" src="https://img.shields.io/badge/Windows-10%20%7C%2011-0a66ff?style=flat-square&logo=windows11&logoColor=white">
  <img alt="Full edition about 5 MB" src="https://img.shields.io/badge/size-~5%20MB-64748b?style=flat-square">
  <img alt="Local LAN only" src="https://img.shields.io/badge/LAN-local%20only-16a36a?style=flat-square">
</p>

<p align="center">
  <a href="https://github.com/nobugd/AirType/raw/main/docs/media/airtype-promo-x-16x9.mp4" title="下载轻语 AirType 宣传片完整版（44 秒，1080p，含配乐）">
    <img src="docs/images/airtype-promo-x-16x9-preview.gif" alt="轻语 AirType 宣传片动态预览：把手机变成电脑的无线语音键盘（44 秒，点击下载 1080p 完整版）" width="100%">
  </a>
</p>

<p align="center">
  <a href="https://github.com/nobugd/AirType/raw/main/docs/media/airtype-promo-x-16x9.mp4"><b>▶ 下载 1080p 完整版</b></a><br>
  <sub>44 秒 · 含配乐 · 约 7 MB ｜ 上方为静音动态预览，点击画面直接下载</sub>
</p>

## 简介

轻语 AirType 把手机变成 Windows 电脑的**无线语音键盘**：手机扫一下二维码即可使用，免装 App、不用电脑麦克风；沿用熟悉的 iOS / Android 手机键盘语音输入、标点与中英混说，文字直达电脑当前光标——特别适合口述 AI 提示词、整理笔记或在办公室小声输入。

<p align="center">
  <a href="#简介">简介</a> ·
  <a href="#核心特性">核心特性</a> ·
  <a href="#两种发送模式">两种模式</a> ·
  <a href="#界面一览">界面</a> ·
  <a href="#快速开始">快速开始</a> ·
  <a href="#悬浮球与桌宠图鉴">桌宠</a> ·
  <a href="#工作方式与隐私">隐私</a> ·
  <a href="#常见问题">常见问题</a> ·
  <a href="#从源码构建">源码构建</a>
</p>

---

## 核心特性

| 能力 | 它为你做什么 |
| :--- | :--- |
| **📱 手机语音，直达电脑光标** | 沿用 iOS / Android 手机键盘的语音输入、标点与中英混说；任意 Windows 编辑器、浏览器或 AI 对话框都能直接接收。 |
| **⚡ 点击发送 + 实时同步** | 先改后发，或边说边出字；`Enter` 提交、`Shift+Enter` 换行原样保留。发送前自动确认电脑焦点位于可编辑输入框。 |
| **🔒 纯局域网 · 隐私友好** | 不录音频、不上传文字、不经过外网服务器；每次连接附带随机令牌，刷新二维码后旧链接立即失效。 |
| **🐱 5 种桌宠 · 2 套主题** | 玻璃球、小猫头像、奶白 / 金渐层趴趴猫、Lucky；Apple 极简与晴空玻璃主题一键同步换肤。 |

## 两种发送模式

| 模式 | 适合场景 | 发送与回车行为 |
| :--- | :--- | :--- |
| **点击发送** | 先口述，稍后再选电脑输入框 | 「输入到电脑」只填文字。「提交 ↵」或 <kbd>Enter</kbd> 会额外向电脑发送一次回车。 |
| **实时同步** | 边说边改 | 只传输改动部分。停止同步时应用最后一次修改，不补回车。检测到失焦时停止同步，保留手机草稿。 |

> [!TIP]
> 可以在等待回执时继续写下一条。回执不确定时，请先核对电脑内容。如果已开始写下一条，点「待核对」查看上一条。草稿仅保留在当前页面，刷新网页或重新扫码前请先复制需要保留的内容。

### 1.1 输入与恢复

- 同一时间只允许一个页面控制实时输入。切换设备前请先停止同步。失联超过 15 秒后，旧会话过期。恢复连接时不会自动重发提交。
- Windows 标准 Edit 控件会先核对原文和光标，再局部替换。其他输入框遇到大段回删、跨行或复杂字符时，可能暂停并提示手动修订。同步期间请勿同时在电脑上移动光标或改字。
- 点击发送模式下，「短语」只把内容插入草稿。手动保存的短语保存在当前浏览器的对应电脑地址和端口下，最多 20 条，请勿保存敏感信息。电脑端在内存中保留最近 5 条完成的输入，含实时提交和非空的停止同步。
- 「输入框就绪」是定期检测的结果。发送回车成功只说明已向 Windows 发出按键，目标应用是否执行仍需自行确认。

## 界面一览

<p align="center">
  <img src="docs/images/desktop-apple.png" alt="轻语 AirType 桌面端界面（Apple 极简主题）" width="100%">
</p>

<p align="center"><sub><b>Apple 极简主题</b> · 电脑端主界面：手机扫码连接与实时输入</sub></p>

| 手机端：口述后发送 / 实时同步 | 桌面悬浮桌宠与右键菜单 |
| :---: | :---: |
| <img src="docs/images/phone.png" width="170" alt="轻语 AirType 手机端输入页"> | <img src="docs/images/context-menu.png" width="600" alt="轻语 AirType 悬浮宠物与右键菜单"> |

<p align="center"><sub>截图中的网络地址、二维码与记录均为演示内容，不连接真实设备。</sub></p>

## 快速开始

> [!IMPORTANT]
> **系统要求**：Windows 10 / 11（x64）＋ Microsoft Edge WebView2 Runtime（Windows 11 默认自带）。

### 1 · 选择版本

从 [Releases 最新版本](https://github.com/nobugd/AirType/releases/latest) 下载压缩包，或直接运行仓库 `dist/` 目录中的程序：

| 版本 | 程序文件 | 体积 | 包含内容 |
| :--- | :--- | :---: | :--- |
| **完整版** | `AirType.exe` | ~5 MB | 全部 5 种悬浮外观（玻璃球、小猫头像、奶白 / 金渐层趴趴猫、Lucky） |
| **精简版** | `AirType-Lite.exe` | ~1 MB | 仅保留**奶白趴趴猫**，隐藏外观切换菜单，其余核心功能一致 |

### 2 · 三步开始

1. **启动程序** — 运行 `AirType.exe`；首次启动如弹出 Windows 防火墙提示，请允许访问**专用网络**。
2. **手机扫码** — 确保手机与电脑连接同一个 Wi-Fi，用手机相机扫描窗口中的二维码，浏览器直接打开输入页。
3. **口述并发送** — 先用鼠标点一下电脑上的目标输入框，再用手机键盘麦克风口述：
    - 点「输入到电脑」只填文字，<kbd>Shift</kbd> + <kbd>Enter</kbd> 换行。
    - 按 <kbd>Enter</kbd>：注入文字并在电脑补按一次回车提交；
    - 实时同步模式下点「提交 ↵」或按 <kbd>Enter</kbd>，补齐当前修改并向电脑发送一次回车。

## 悬浮球与桌宠图鉴

点击主界面右上角**设置**，或右键**悬浮球 / 托盘图标 → 悬浮球外观**即可即时切换（精简版固定为奶白趴趴猫）：

| 玻璃球 | 小猫头像 | 趴趴猫 · 奶白 | 趴趴猫 · 金渐层 | Lucky · 灰蓝胸背带 |
| :---: | :---: | :---: | :---: | :---: |
| <img src="docs/images/pet-glass.png" width="84" alt="玻璃球"> | <img src="docs/images/pet-cathead.png" width="84" alt="小猫头像"> | <img src="docs/images/pet-cream.png" width="112" alt="奶白趴趴猫"> | <img src="docs/images/pet-gold.png" width="112" alt="金渐层趴趴猫"> | <img src="docs/images/pet-lucky.png" width="112" alt="Lucky 灰蓝胸背带小猫"> |
| 极简半透明玻璃球 | 紧凑静态猫脸 | 眨眼 · 打哈欠 · 趴睡 · 挥爪 | 暖金渐变 · 同款全套动效 | 8×11 图集 · 16 向张望 · 奔跑 |

- **桌宠交互**：鼠标停留约 0.3 秒即可预览当前配对二维码，无需先打开主窗口。停在二维码上会保持显示，移开约半秒后收起；单击仍打开主窗口；拖到屏幕任意边缘自动收起并随机探头。小猫半藏时，悬停会让它轻轻探身、朝指针伸一次爪，指针停住后就收爪。<kbd>Ctrl</kbd> + <kbd>滚轮</kbd> 连续缩放（80%–200%，默认 120%）。
- **双主题**：默认 **Apple 极简**；点击标题栏主题按钮切换到 **晴空玻璃**，主窗口、右键菜单与提示气泡同步换肤并记住选择。
- **自定义桌宠**：图集格式与接入流程见 [宠物素材规范](docs/PET_ASSET_SPEC.md)。

## 工作方式与隐私

```mermaid
flowchart LR
    A["手机键盘<br>语音 · 打字"] -->|"同一 Wi-Fi · 局域网 HTTP<br>随机令牌校验"| B["本机 C# 服务"]
    B --> C["Windows SendInput"]
    C --> D["电脑当前光标"]
    classDef device fill:#eaf3ff,stroke:#0a66ff,stroke-width:1.5px,color:#0b1220
    classDef core fill:#0a66ff,stroke:#0754d6,stroke-width:1.5px,color:#ffffff
    class A,D device
    class B,C core
```

- **不录音频**：语音识别与标点由手机键盘完成，轻语只接收已经成文的文字。
- **不上传**：没有外网服务器；文字只在自己的电脑与同一 Wi-Fi 内的手机之间传输。
- 启动、刷新二维码或切换电脑地址时会重新生成令牌。地址变化后请重新扫码。
- 服务监听 IPv4 网络接口，请将防火墙访问范围限制在可信专用网络。单条上限为 10,000 个 UTF-16 单元。

> [!WARNING]
> 局域网通信为明文 HTTP。请只在可信的家庭或办公 Wi-Fi 下使用，不要把扫码链接发给他人或暴露到公共网络。

## 常见问题

<details>
<summary><b>为什么文字没有出现在电脑上？</b></summary>

请先用鼠标点一下电脑上的目标输入框（不要停留在轻语窗口内）再发送；发送前轻语会检查当前焦点是否在可编辑输入框，不在输入框时文字不会发出，会保留在手机上。另外，以**管理员权限**运行的窗口受 Windows 权限隔离限制，普通权限的轻语无法直接注入。
</details>

<details>
<summary><b>远程控制另一台电脑时可以用轻语吗？</b></summary>

可以。轻语会自动识别 Windows 远程桌面、ToDesk、向日葵、RustDesk、AnyDesk、TeamViewer、Moonlight、Parsec 等常见远程控制窗口，先点选远程屏幕里的目标输入框，再用手机发送即可。远程窗口会改用**剪贴板粘贴**送入文字，并在约 1.4 秒后自动恢复原剪贴板文本；请保持远程软件的剪贴板同步开启。远程窗口无法检测远程电脑内部是否切换了输入框，实时同步期间请勿在远程电脑上切换输入位置。

如果使用其他远程软件、浏览器远程桌面，或识别不到远程窗口，请在电脑端 **设置 → 输入 → 远程控制兼容模式** 中手动开启。若远程控制软件以管理员身份运行，也需要以管理员身份运行轻语。
</details>

<details>
<summary><b>手机打不开扫码页面怎么办？</b></summary>

1. 确认手机与电脑连接在**同一个 Wi-Fi**（关闭纯蜂窝网络）。
2. 允许轻语 AirType 通过 Windows **专用网络**防火墙。
3. 若电脑有多张网卡，点击主窗口左下角网络地址切换后重新扫码。
</details>

<details>
<summary><b>实时同步会误填到别的窗口吗？</b></summary>

轻语在写入前、分批输入之间和补按回车前检查焦点。部分自绘控件可能共用窗口句柄，无法保证识别每次切换。输入期间请尽量避免切换窗口。检测到异常时，先核对电脑已有内容，再决定是否补发。
</details>

<details>
<summary><b>需要电脑麦克风或安装手机 App 吗？</b></summary>

都不需要。手机浏览器扫码即可打开输入页，语音输入由手机自带键盘完成；电脑只需与手机处于同一个 Wi-Fi。
</details>

<details>
<summary><b>怎么移动、缩放桌宠或切换主题？</b></summary>

将鼠标停在桌宠或悬浮球上可预览二维码，移到二维码上保持显示；单击打开主窗口，拖动到屏幕边缘会自动收起并定时探头；<kbd>Ctrl</kbd> + <kbd>滚轮</kbd> 可在 80%–200% 间缩放。预览不占用键盘焦点，扫码链接随当前连接更新。主题在标题栏切换，桌宠外观可在主界面设置或右键悬浮球 / 托盘图标切换（精简版固定为奶白趴趴猫）。
</details>

## 从源码构建

仅需 Windows 10/11（x64）与系统自带的 .NET Framework 4.8 `csc.exe`，无需额外 SDK。构建前请先退出正在运行的轻语：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1                 # 完整版 + 精简版
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Full   # 仅完整版 → dist\AirType.exe
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Lite   # 仅精简版 → dist\AirType-Lite.exe
```

## 第三方组件

| 组件 | 许可文件 |
| :--- | :--- |
| [QRCoder](https://github.com/codebude/QRCoder) | `QRCoder.LICENSE.txt` |
| Microsoft Edge WebView2 | `lib/WebView2/LICENSE.txt` |

---

<p align="center">
  <sub>如果轻语让输入轻松了一点，欢迎点个 ⭐ Star，或把宣传片分享给同样在 AI 时代敲键盘的朋友。</sub>
</p>

<p align="center">
  <a href="https://github.com/nobugd/AirType/releases/latest">下载最新版</a> ·
  <a href="https://github.com/nobugd/AirType/issues">问题反馈</a> ·
  <a href="README_EN.md">English README</a>
</p>
