# 轻语 AirType

[![中文](https://img.shields.io/badge/语言-中文-brightgreen)](README.md) [![English](https://img.shields.io/badge/Language-English-blue)](README_EN.md) [![Release](https://img.shields.io/github/v/release/nobugd/AirType?label=Windows%20Release)](https://github.com/nobugd/AirType/releases/latest)

**把手机变成 Windows 电脑的无线语音键盘。**  
扫码即用，免装手机 App，无需电脑麦克风；同一 Wi-Fi 下纯局域网直连，用手机键盘口述的文字直达电脑当前光标处——特别适合口述 AI 提示词、整理笔记或在办公室小声输入。

![轻语 AirType 桌面端界面](docs/images/desktop-apple.png)

| 手机端：口述后发送 / 实时同步 | 桌面悬浮宠物与快捷菜单 |
| :---: | :---: |
| <img src="docs/images/phone.png" width="260" alt="轻语 AirType 手机端输入页"> | <img src="docs/images/context-menu.png" width="280" alt="轻语 AirType 悬浮宠物与右键菜单"> |

> 截图中的网络地址、二维码与记录均为演示内容，不连接真实设备。

---

## 核心特性

- **手机语音直达电脑光标**：沿用你熟悉的 iOS / Android 手机键盘语音输入、标点与中英混说，任意 Windows 编辑器、浏览器或 AI 对话框都能直接接收。
- **点击发送 + 实时同步双模式**：支持编辑确认后按 `Enter` 发送，并在电脑上补按一次回车提交（等同点击发送；`Shift+Enter` 换行，多行原文会完整保留在电脑输入框中）；点「发送到电脑」按钮只注入文字、不额外回车。也可切换「实时同步」边说边增量出字，此时按 `Enter` 只把已同步内容提交发送并清空手机输入框，不会重复注入文字；一旦电脑切换焦点窗口，自动停止同步并清空手机输入框，避免误填。
- **Apple 极简 / 晴空玻璃双主题**：默认使用 Apple 极简风格，标题栏一键切换，主窗口、右键菜单与提示气泡同步换肤并记住选择。
- **可互动桌宠悬浮球**：提供 5 种外观、贴边自动隐藏与定时探头；支持右键菜单或 `Ctrl + 滚轮` 缩放大小（80%–200%，默认 120%）。
- **纯局域网 · 隐私友好**：不录制音频、不经由外网服务器；每次连接附带随机令牌，刷新二维码后旧链接立即失效。

---

## 快速开始

> 系统要求：Windows 10 / 11（x64）与 Microsoft Edge WebView2 Runtime（Windows 11 默认自带）。

### 1. 下载版本

从 [Releases 最新版本](https://github.com/nobugd/AirType/releases/latest) 下载压缩包（或直接使用仓库 `dist/` 目录）：

| 版本 | 程序文件 | 体积 | 说明 |
| :--- | :--- | :---: | :--- |
| **完整版** | `AirType.exe` | ~5 MB | 包含全部 5 种悬浮外观（玻璃球、小猫头像、奶白/金渐层趴趴猫、Lucky） |
| **精简版** | `AirType-Lite.exe` | ~1 MB | 仅保留**奶白趴趴猫**，隐藏外观切换菜单，其余核心功能完全一致 |

### 2. 三步使用

1. **启动程序**：运行 `AirType.exe`（首次启动若弹出防火墙提示，请允许访问**专用网络**）。
2. **手机扫码**：确保手机与电脑在同一 Wi-Fi，用手机扫描窗口二维码打开输入页。
3. **口述发送**：先点一下电脑上的目标输入框，再用手机键盘麦克风口述，点「发送到电脑」（只输入文字，`Shift+Enter` 产生的换行会原样保留）或按 `Enter`（输入文字并在电脑按一次回车提交）即可；实时同步模式下按 `Enter` 会直接提交已同步的文字并清空手机输入框。

---

## 悬浮球与桌宠图鉴

点击主界面右上角**设置按钮**，或右键**悬浮球 / 托盘图标 → 悬浮球外观**即可即时切换（精简版固定为奶白趴趴猫）：

| 玻璃球 | 小猫头像 | 趴趴猫 · 奶白 | 趴趴猫 · 金渐层 | Lucky · 灰蓝胸背带 |
| :---: | :---: | :---: | :---: | :---: |
| <img src="docs/images/pet-glass.png" width="92" alt="玻璃球"> | <img src="docs/images/pet-cathead.png" width="92" alt="小猫头像"> | <img src="docs/images/pet-cream.png" width="116" alt="奶白趴趴猫"> | <img src="docs/images/pet-gold.png" width="116" alt="金渐层趴趴猫"> | <img src="docs/images/pet-lucky.png" width="116" alt="Lucky 灰蓝胸背带小猫"> |
| 极简半透明玻璃球 | 紧凑静态猫脸 | 眨眼·打哈欠·趴睡·挥爪 | 暖金渐变·同款全套动效 | 8×11 图集·16向张望·奔跑 |

- **交互**：单击打开主窗口，拖到屏幕四边自动收起并随机探头，`Ctrl + 滚轮` 连续缩放。
- **自定义宠物**：图集格式与接入流程见 [宠物素材规范](docs/PET_ASSET_SPEC.md)。

---

## 常见问题

<details>
<summary><b>为什么电脑上没有出现文字？</b></summary>

请先用鼠标点一下电脑上的目标输入框（不能停留在轻语窗口内）再发送。另外，部分以**管理员权限**运行的窗口受 Windows 权限隔离限制，普通权限的轻语无法直接输入。
</details>

<details>
<summary><b>手机打不开扫码页面怎么办？</b></summary>

1. 确认手机与电脑连接在**同一个 Wi-Fi**（关闭纯蜂窝网络）。
2. 允许轻语 AirType 通过 Windows **专用网络**防火墙。
3. 若电脑有多张网卡，点击主窗口左下角网络地址切换后重新扫码。
</details>

<details>
<summary><b>实时同步会误填到别的窗口吗？</b></summary>

不会。实时同步会持续监测电脑输入框焦点；一旦你点击了另一个输入框或其他窗口，手机会自动停止同步、清空输入框并切回「点击发送」。
</details>

<details>
<summary><b>工作方式与隐私说明</b></summary>

```text
手机键盘语音/打字 → 局域网 HTTP（随机令牌） → 本机 C# 服务 → Windows SendInput → 电脑光标处
```

轻语 AirType 不录音频、不联网上传；但局域网通信为明文 HTTP，请仅在可信的家庭或办公 Wi-Fi 下使用，不要泄露扫码链接（单条上限 10,000 字符）。
</details>

---

## 从源码构建

仅需 Windows 10/11（x64）与系统自带 .NET Framework 4.8 `csc.exe`，无需额外安装 SDK。构建前请先退出正在运行的程序：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1                 # 构建完整版 + 精简版
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Full   # 仅完整版 (dist\AirType.exe)
powershell -ExecutionPolicy Bypass -File .\build.ps1 -Edition Lite   # 仅精简版 (dist\AirType-Lite.exe)
```

## 第三方组件

- [QRCoder](https://github.com/codebude/QRCoder)（`QRCoder.LICENSE.txt`）
- Microsoft Edge WebView2（`lib/WebView2/LICENSE.txt`）
