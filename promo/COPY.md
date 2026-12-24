# 轻语 AirType · 宣传片与发布文案

## 1. 交付物

| 平台 | 文件 | 规格 | 用法 |
| :--- | :--- | :--- | :--- |
| X | `assets/out/airtype-promo-x-16x9.mp4` | 1920×1080 · 30fps · 44s · 13.1 MB · H.264 + AAC | 主视频（横屏信息流） |
| X | `assets/out/cover-x-16x9.png` | 1920×1080 | 封面 / 首图 |
| 小红书 | `assets/out/airtype-promo-xhs-3x4.mp4` | 1080×1440 · 30fps · 40s · 10.3 MB · H.264 + AAC | 主视频（3:4 竖屏） |
| 小红书 | `assets/out/cover-xhs-3x4.png` | 1080×1440 | 自定义封面 |
| 小红书 | `assets/out/cover-xhs-3x4-alt.png` | 1080×1440 | 备用封面（疑问句钩子版） |

> **仓库说明**：上表的 `assets/out/...` 是本地生成产物，已在 `promo/.gitignore` 中忽略，按 [§5 重新生成](#5-重新生成) 即可得到；已入库、README 实际引用的是 `docs/media/airtype-promo-x-16x9.mp4`（约 7 MB 压缩副本）、`docs/images/airtype-promo-x-16x9-preview.gif` 与 `docs/images/airtype-promo-x-16x9-cover.jpg`。

> 两个视频共用一套原创配乐（90 BPM，D 大调，程序合成，无第三方版权素材）。BGM 已混入成片；不需要额外加音乐。

### 成片结构

| 时间（X 版 / 小红书版） | 段落 | 画面与信息 |
| :--- | :--- | :--- |
| 0–4.7s / 0–4.0s | 钩子 | 「电脑上打字，还在硬敲键盘？」写提示词 · 记笔记 · 回消息 |
| 4.7–9.3s / 4.0–8.7s | 产品亮相 | 轻语 AirType：把手机，变成电脑的无线语音键盘 |
| 9.3–14.0s / 8.7–13.3s | 三步上手 | 打开电脑端 → 手机扫码 → 开口发送 |
| 14.0–22.7s / 13.3–20.7s | 实时演示 | 手机说，电脑出；按 Enter 提交，手机输入框清空 |
| 22.7–28.7s / 20.7–26.0s | 两种模式 | 点击发送（可先改再发、保留换行）/ 实时同步（边说边出字） |
| 28.7–33.3s / 26.0–30.7s | 隐私 | 只在你的 Wi-Fi 里：局域网直连、随机令牌、不录音频 |
| 33.3–38.0s / 30.7–35.3s | 桌宠 | 5 种悬浮外观、贴边隐藏、Ctrl+滚轮缩放、双主题 |
| 38.0–44.0s / 35.3–40.0s | 收尾 | 让手机，成为电脑的无线语音键盘 + GitHub 地址 |

---

## 2. X（Twitter）文案

发布时上传 `airtype-promo-x-16x9.mp4`，封面选 `cover-x-16x9.png`。

### 方案 A · 中文单条（推荐，224/280 加权字符）

```text
把手机变成 Windows 的无线语音键盘 📱

扫码即开，免装 App；用手机键盘语音输入，文字直达电脑光标。
点击发送 / 实时同步双模式 · 纯局域网 · 不录音不上传
Win 10/11，约 5 MB

44 秒看完 ↓
github.com/nobugd/AirType
#AI工具 #效率工具
```

### 方案 B · English single post（271/280 加权字符）

```text
Turn your phone into a wireless voice keyboard for Windows.

Scan a QR code, dictate with your phone keyboard, and text lands at your PC cursor. Review-then-send or live sync. Local Wi-Fi only, ~5 MB, no mobile app.

44s demo ↓
github.com/nobugd/AirType
#AI #Productivity
```

### 方案 C · 中文 Thread（5 条，每条 ≤280 加权字符）

**1/5**

```text
写 AI 提示词，还在用键盘硬敲？

我做了一个小工具「轻语 AirType」：把手机变成 Windows 的无线语音键盘。

不用装手机 App，扫码就用；不用电脑麦克风，开口即成字。

44 秒宣传片 👇
```

**2/5**

```text
怎么用？三步：
① 电脑打开 AirType，手机连同一 Wi-Fi
② 相机扫码，手机浏览器直接打开输入页
③ 点一下电脑输入框，用手机键盘语音输入

文字直达当前光标：AI 对话框、编辑器、浏览器都行，中英混说也顺手。
```

**3/5**

```text
两种发送方式：
· 点击发送：先在手机上改好再发；Enter 输入并回车提交，Shift+Enter 换行原样保留。
· 实时同步：边说边出字；按 Enter 只提交已同步内容并清空手机框，不重复注入。电脑切换焦点会自动停止，避免误填。
```

**4/5**

```text
隐私和体积：
· 手机 ↔ 电脑局域网直连，不经过外网服务器
· 轻语不录音频、不上传文字；语音识别由手机键盘完成
· 随机令牌，刷新二维码旧链接立即失效
· Windows 10/11，完整版约 5 MB，精简版约 1 MB
```

**5/5**

```text
还附赠一只会趴在桌边的桌宠：5 种外观，贴边自动隐藏，Ctrl+滚轮缩放；支持 Apple 极简 / 晴空玻璃双主题。

下载 & 源码：
github.com/nobugd/AirType

（局域网为明文 HTTP，请只在可信 Wi-Fi 下使用。）
```

### 发布补充

- 视频 ALT 文本：`轻语 AirType 宣传片：手机扫码后，用手机键盘语音输入，文字实时出现在 Windows 电脑光标处；支持点击发送和实时同步，纯局域网直连。`
- 置顶回复（自用补充，不计入主帖字数）：

```text
补充：只支持 Windows 10/11；手机和电脑要在同一个 Wi-Fi。语音识别由手机自带键盘完成，轻语本身不录音、不上传；局域网是明文 HTTP，别在公共 Wi-Fi 用，也别公开分享扫码链接。
```

- 发布时间：工作日 12:00–13:00 或 21:00–23:00（北京时间）；配 English 方案可覆盖海外时区。
- 不建议在 X 正文写「开源免费」：仓库目前未见明确开源许可证，按「GitHub 可下载」表述更稳妥。

---

## 3. 小红书文案

发布时上传 `airtype-promo-xhs-3x4.mp4`，封面选 `cover-xhs-3x4.png`（产品名版，推荐）；想用疑问句钩子可换 `cover-xhs-3x4-alt.png`。

### 标题备选（均 ≤20 字）

1. **把手机变成电脑语音键盘！**（推荐，12 字）
2. 写提示词不用手敲了…（10 字）
3. 5MB 小工具：手机开口，电脑出字（16 字）
4. 电脑打字，用手机开口说（11 字）

### 正文（长版，688 字符）

```text
写 AI 提示词、记笔记、回消息……
电脑上打字，还在一个字一个字硬敲吗？😮‍💨

分享一个我最近在用的 Windows 小工具：轻语 AirType。
它能把手机变成电脑的无线语音键盘——手机开口说，文字直接出现在电脑光标处。

📱 不用装手机 App
电脑上打开软件 → 手机扫一下二维码 → 浏览器直接开用。iOS / Android 都行，用的还是你熟悉的手机输入法语音。

💻 电脑不用麦克风
语音识别交给手机键盘，文字通过同一个 Wi-Fi 送到电脑。AI 对话框、备忘录、浏览器、编辑器都能接。

⌨️ 两种模式，随你切换
· 点击发送：先在手机上改好再发；Enter 提交，Shift+Enter 的换行也会保留。
· 实时同步：边说边出字，适合口述长提示词；电脑一切换窗口就自动停止并清空，不怕填错地方。

🔒 纯局域网，更安心
不经过外网服务器；轻语不录音频、不上传文字；扫码链接带随机令牌，刷新二维码旧链接就失效。

🐱 顺便收获一只桌宠
5 种悬浮外观，拖到屏幕边会自动藏起来探头，Ctrl+滚轮能缩放；还有 Apple 极简 / 晴空玻璃两套主题。

📦 Windows 10 / 11
完整版约 5 MB，精简版约 1 MB，都很轻。

⚠️ 小提醒：局域网通信是明文 HTTP，建议只在可信的家庭 / 办公 Wi-Fi 下用，别把扫码链接发给别人。

GitHub 搜：nobugd/AirType
（或看评论区置顶）

#AI工具 #效率工具 #电脑技巧 #语音输入 #Windows技巧 #打工人效率 #提示词 #桌宠 #软件推荐 #数码好物
```

### 正文（精简版，适合做「图文 + 视频」快速阅读）

```text
电脑打字不想手敲？把手机变成 Windows 的无线语音键盘 ⌨️📱

「轻语 AirType」的用法只有三步：
1️⃣ 电脑打开软件，手机连同一个 Wi-Fi
2️⃣ 手机扫码，浏览器直接用，免装 App
3️⃣ 点一下电脑输入框，用手机键盘语音输入

文字直接落到光标处，AI 对话框、备忘录、浏览器都能用。
两种模式：点击发送（先改再发，换行保留）/ 实时同步（边说边出字，切换窗口自动停止）。
纯局域网直连，不录音、不上传，扫码链接带随机令牌。
还送 5 种悬浮桌宠 + 双主题，完整版约 5 MB。

⚠️ 仅 Windows 10/11；局域网为明文 HTTP，请在可信 Wi-Fi 下使用。

GitHub：nobugd/AirType

#AI工具 #效率工具 #电脑技巧 #语音输入 #Windows技巧 #提示词 #桌宠
```

### 置顶评论

```text
工具名：轻语 AirType
下载 / 源码：GitHub 搜 nobugd/AirType
系统：Windows 10 / 11（精简版约 1 MB，完整版约 5 MB）
注意：手机和电脑要连同一个 Wi-Fi；局域网是明文 HTTP，别在公共网络用，也别公开分享扫码链接～
你们更想试「点击发送」还是「实时同步」？
```

### 小红书发布建议

- 视频比例用 3:4（1080×1440），信息流里占屏更稳；封面大标题在手机上不用点开也能读清。
- 封面文字已控制在安全区内；正文前 2 行是钩子，发布后不要频繁编辑前两行。
- 标签取 8–10 个即可，正文里的 10 个标签可直接用；也可替换 1–2 个为 `#语音输入法` `#桌面搭子`。
- 外链在站内不可点击，正文只写「GitHub 搜 nobugd/AirType」，链接放评论区置顶即可。
- 发布时间：工作日 12:00–13:00、18:30–20:00 或 22:00 后；周末上午 10:00–11:30。
- 评论区可引导互动：「你会用来写提示词还是记笔记？」「最喜欢哪只桌宠？」比单纯求赞更容易起评论。

---

## 4. 口径与事实核查

写文案时请保留这些边界，避免评论区翻车：

- **不是系统级语音输入法**：语音识别/标点由手机自带键盘（iOS / Android）完成；轻语负责把文字从手机经局域网送到 Windows 光标处，不录音频、不上传。
- **仅 Windows 10 / 11（x64）**，需要 Microsoft Edge WebView2 Runtime（Windows 11 默认自带）。不支持 macOS。
- **手机与电脑必须在同一 Wi-Fi**；首次启动若弹出防火墙提示，需允许专用网络。
- **实时同步的边界**：电脑切换焦点窗口会自动停止同步并清空手机输入框；在实时同步下按 Enter 只提交已同步内容并清空手机框，不会重复注入。
- **Enter 与按钮的区别**：`Enter` 注入文字并在电脑按一次回车提交；`Shift+Enter` 换行会保留；点「发送到电脑」按钮只注入文字、不额外回车。
- **隐私表述**：可以说「不录音频、不上传文字、无外网服务器、随机令牌、刷新即失效」；不要说「端到端加密」——局域网通信是明文 HTTP，仅建议在可信 Wi-Fi 使用，单条上限 10,000 字符。
- **体积**：完整版约 5 MB（5 种悬浮外观），精简版约 1 MB（仅奶白趴趴猫，其余功能一致）。
- **许可证**：仓库中只有第三方组件（QRCoder、WebView2）的许可证文件，未见到项目自身的 LICENSE；对外说「GitHub 可下载」即可，不要写「开源免费」。

---

## 5. 重新生成

```bash
cd promo
npm install
node make-audio.mjs landscape
node make-audio.mjs portrait
node render.mjs --format landscape --mode video
node render.mjs --format portrait --mode video
node mux.mjs
# 可选：重新生成封面（随后重命名）
node render.mjs --format landscape --mode stills --times 4.35 --cover 1 --outdir assets/out --prefix cover-tmp
node render.mjs --format portrait --mode stills --times 3.96 --cover 1 --outdir assets/out --prefix cover-tmp
node render.mjs --format portrait --mode stills --times 3.72 --outdir assets/out --prefix cover-tmp
# README 顶部播放封面（输出到 docs/images/airtype-promo-x-16x9-cover.jpg）
node make-poster.mjs
# README 专用媒体（<10 MB MP4 副本 + 顶部动态预览 GIF）
node make-readme-assets.mjs
```

- 工程源码：`promo/index.html`、`promo/style.css`、`promo/timeline.js`、`promo/render.mjs`、`promo/make-audio.mjs`、`promo/mux.mjs`。
- 所有画面由同一套 DOM/CSS 时间线逐帧截图，帧率稳定、无录屏掉帧；改文案或配色后直接重跑即可。
- 渲染前请先把 `NotoSansSC-VF.ttf`、`NotoSerifSC-VF.ttf` 放入 `promo/assets/fonts/` 并分别命名为 `AirSans.ttf`、`AirSerif.ttf`（字体文件体积较大，已忽略，不入库）。
- `promo/assets/out/` 与 `promo/assets/audio/*.wav` 为可重新生成的产物，同样已忽略；仅 `docs/` 下的 README 发布副本随仓库分发。
