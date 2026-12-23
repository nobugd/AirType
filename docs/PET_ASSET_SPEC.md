# 轻语 AirType 宠物素材规范（Atlas v1）

本规范沿用 `Lucky` 素材包（`lucky-photo-26`）的制作方式，定义一套可直接接入轻语 AirType 的桌面宠物图集标准。新宠物只需提供一张透明背景的 8×11 图集和同名元数据，即可获得待机、拖动、挥手、跳跃、等待、睡觉、贴边探头等完整交互。

## 1. 目录与文件

建议每个宠物使用独立目录，并保留生成来源以便复查：

```text
pets/<pet-id>/
├─ pet_request.json          # 生成请求与行定义（来源元数据）
├─ final/
│  ├─ spritesheet-extended.png   # 最终图集：1536×2288
│  └─ previews/                  # 可选：GIF/PNG 预览
└─ qa/
   └─ validation.json            # 透明通道、色边、单元格检查结果
```

接入项目时，只需放入：

```text
src/PhoneInput/sprites/<pet-id>-atlas.png   # 图集，必须为 1536×2288
```

并在 `build.ps1` 中增加一条嵌入资源：

```powershell
"/resource:$(Join-Path $sourceDir 'sprites\lucky-atlas.png'),PhoneInput.sprites.lucky-atlas.png",
```

## 2. 图集规格

| 项目 | 要求 |
| --- | --- |
| 画布尺寸 | `1536 × 2288` 像素 |
| 网格 | 8 列 × 11 行 |
| 单元格 | `192 × 208` 像素，行优先排列 |
| 颜色模式 | 32 位 RGBA（`Format32bppArgb`），透明背景 |
| 边缘 | 不得残留白边、黑边、色键绿边或硬切锯齿 |
| 阴影 | 单元格内不烘焙落地阴影；运行时统一绘制接触阴影 |
| 注册点 | 每行所有帧使用同一地面线与水平重心，建议地面线 `y=201`（单元格内） |
| 缩放 | 同一宠物所有动作保持相同身体比例，不做逐帧缩放 |
| 方向 | 左右移动必须提供独立行；正面、侧面、张望方向各自独立 |
| 留白 | 角色四周保留安全边距，任何姿态不得溢出单元格 |

## 3. 行定义

`Lucky` 图集使用的行定义如下，后续宠物默认沿用同一行顺序；如某个动作不是必需，也必须保留空行，不能移动其他行的编号。

| 行 | 状态名 | 帧数 | 用途 | 建议帧时长 |
| --- | --- | --- | --- | --- |
| 0 | `idle` | 6 | 待机、呼吸、眨眼 | 380–520 ms |
| 1 | `running-right` | 8 | 向右拖动循环 | 90–120 ms |
| 2 | `running-left` | 8 | 向左拖动循环 | 90–120 ms |
| 3 | `waving` | 4 | 悬停挥爪、招呼 | 100–130 ms |
| 4 | `jumping` | 5 | 按下/跳跃/ playful 反应 | 90–120 ms |
| 5 | `failed` | 8 | 失败、受挫、取消反馈 | 120–160 ms |
| 6 | `waiting` | 6 | 等待、犯困、输入中 | 180–260 ms |
| 7 | `running` | 6 | 执行任务中 | 110–150 ms |
| 8 | `review` | 6 | 完成、满意、闭眼休息 | 260–420 ms |
| 9 | `look-row-9` | 8 | 张望方向 `000°`–`157.5°`（每帧 22.5°） | 150–200 ms |
| 10 | `look-row-10` | 8 | 张望方向 `180°`–`337.5°`（每帧 22.5°） | 150–200 ms |

> 说明：行 9 和行 10 合起来构成 16 个均匀方向。运行时可连续播放形成左右张望，也可按方向索引停留。`Lucky` 的睡眠使用 `review` 行第 3、4 帧（闭眼放松状态）；可在新宠物中直接提供更贴近睡眠的 `review` 帧。

## 4. 元数据格式

`pet_request.json` 至少包含以下字段，供生成工具和人工核对使用：

```json
{
  "pet_id": "lucky",
  "display_name": "Lucky",
  "description": "照着原照片制作的金棕圆脸小猫，戴着灰蓝胸背带.",
  "sprite_version_number": 2,
  "atlas": {
    "columns": 8,
    "rows": 11,
    "cell_width": 192,
    "cell_height": 208,
    "width": 1536,
    "height": 2288
  },
  "rows": [
    { "state": "idle", "row": 0, "frames": 6, "purpose": "calm resting, breathing, and blinking loop" },
    { "state": "running-right", "row": 1, "frames": 8, "purpose": "rightward drag movement loop" },
    { "state": "running-left", "row": 2, "frames": 8, "purpose": "leftward drag movement loop" },
    { "state": "waving", "row": 3, "frames": 4, "purpose": "greeting or attention gesture" },
    { "state": "jumping", "row": 4, "frames": 5, "purpose": "hover or playful jump" },
    { "state": "failed", "row": 5, "frames": 8, "purpose": "blocked, failed, or cancelled reaction" },
    { "state": "waiting", "row": 6, "frames": 6, "purpose": "waiting for approval, help, or user input" },
    { "state": "running", "row": 7, "frames": 6, "purpose": "active task work or processing" },
    { "state": "review", "row": 8, "frames": 6, "purpose": "ready or completed output review" },
    { "state": "look-row-9", "row": 9, "frames": 8, "directions": ["000", "022.5", "045", "067.5", "090", "112.5", "135", "157.5"] },
    { "state": "look-row-10", "row": 10, "frames": 8, "directions": ["180", "202.5", "225", "247.5", "270", "292.5", "315", "337.5"] }
  ]
}
```

`pet_id` 必须是小写 ASCII，仅含 `a-z`、`0-9` 和 `-`，并作为表情包资源前缀使用，例如 `lucky` 对应 `PhoneInput.sprites.lucky-atlas.png`。

## 5. 在 AirType 中的状态映射

运行时以 192×208 单元格读取图集，按下列规则播放：

| 交互 | 使用行/帧 | 说明 |
| --- | --- | --- |
| 待机 | 行 0，6 帧循环 | 慢速循环呼吸与眨眼，默认 450 ms/帧 |
| 张望 | 行 9→行 10，16 帧循环 | 每 180 ms 前进一帧，形成 360° 张望 |
| 悬停挥爪 | 行 3，4 帧循环 | 115 ms/帧；进入悬停前 100 ms 显示待机首帧 |
| 按住未拖动 | 行 4 第 1 帧 | 保持警觉/准备姿态 |
| 拖动 | 行 1（向右）或行 2（向左） | 105 ms/帧，方向随鼠标移动切换 |
| 犯困/等待 | 行 6，6 帧循环 | 230 ms/帧，用于进入睡眠前 |
| 入睡过渡 | 行 8 第 0–2 帧 | 270 ms/帧 |
| 睡眠 | 行 8 第 3、4 帧交替 | 1300 ms 切换，并叠加运动 `z` 字母 |
| 贴边探头 | 行 1/2（侧面）或行 0（上下） | 左右边用移动行侧脸，上下边用正面帧；保持朝向与回弹 |

绘制尺寸保持 192:208 的自然比例，不拉伸；统一使用 69 逻辑像素高度，居中落在 `112×88` 的宠物窗口内。

## 6. 接入步骤

1. **准备图集**：按第 2、3 节生成并导出 `sprites/<pet-id>-atlas.png`，确认无损透明、无残留色边。
2. **嵌入资源**：在 `build.ps1` 添加 `/resource:...` 条目，资源名为 `PhoneInput.sprites.<pet-id>-atlas.png`。
3. **注册枚举**：在 `FloatingBallMode` 增加新值；`IsPetMode`、`ActiveSpritePrefix` 返回对应 id；`LoadPetSprites()` 加载图集。
4. **渲染分支**：在 `DrawFullBodyCat` / `DrawPeekingCat` 中根据枚举走图集分支；不要复制已有宠物的临时尺寸，统一按 69 逻辑像素高度与自然比例绘制。
5. **菜单与偏好**：在 `MainForm.BuildAppearanceMenu()` 添加外观项，并在 `LoadAppearancePreference` / `SetAppearance` 中加入 `<pet-id>` 读写。
6. **文档**：在 README 的宠物图鉴补充新外观、花色、动画和入口截图。

## 7. 验收清单

- 图集尺寸严格为 `1536×2288`，网格 `8×11`，每格 `192×208`。
- 透明通道检查：无纯色背景残留、无 Chroma 色边；肉眼检查深色/浅色桌面均无白边或黑边。
- 每行帧数与 `pet_request.json` 一致；空单元格保持完全透明。
- 所有帧地面线一致，切换动作无上下跳动；朝左/朝右方向不混淆。
- 待机、悬停挥手、拖动左右、贴边探头、睡眠至少各实机验证一次。
- 宠物窗口无透明边缘漏底，圆角/贴边收起与既有宠物一致。

## 8. 与旧版 17 帧宠物包的关系

旧版宠物使用 17 张 `256×192` 单帧 PNG（`<prefix>-idle.png`、`<prefix>-play-blink.png` 等），仍受现有加载器支持；新宠物优先采用本规范的 `8×11` 图集，便于一次生成完整动作并避免丢帧。若必须沿用旧格式，可按以下映射从图集拆帧：

| 旧资源 | 推荐图集来源 |
| --- | --- |
| `idle` | 行 0 第 0 帧 |
| `play-blink` | 行 0 第 4 帧 |
| `play-look` | 行 9 第 3 帧 |
| `play-paw` | 行 3 第 2 帧 |
| `wake` / `grab*` | 行 4 / 行 3 |
| `yawn*` / `sleep-down` | 行 6 / 行 8 第 0–2 帧 |
| `sleep-1` / `sleep-2` | 行 8 第 3、4 帧 |
| `peek*` | 行 1/2 与行 0 |

---

规范版本：`atlas-v1` · 参考实现：`Lucky`（`src/PhoneInput/sprites/lucky-atlas.png`）
