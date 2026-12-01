# AirMarkdown 0.2 视觉与交互规格

状态：**已实现于 0.1.0 构建（2026-12-01）**

- 浅色稿：[ui-v0.2-mockup.png](ui-v0.2-mockup.png)
- 深色稿：[ui-v0.2-mockup-dark.png](ui-v0.2-mockup-dark.png)
- App icon：[ui-v0.2-app-icons.png](ui-v0.2-app-icons.png)
- 可交互稿：[ui-v0.2-mockup.html](ui-v0.2-mockup.html)；深色入口 `?theme=dark`
- 实际截图：[浅色](../images/mainwindow.png) / [深色](../images/mainwindow-dark.png)
- 基准：1200 × 800，100% 缩放，Windows 字体度量

## 1. 已确认决策

- 文件名以**整个窗口**居中。
- 侧栏顺序：打开文件 / 打开文件夹 / 刷新。
- 最近文件使用 **history** 图标。
- 图片舞台固定 **380 px** 高。
- 深色主题只换 token，不改布局。
- 提高 `InkTertiary` 小字对比度。
- App icon：**A · M↓**。

## 2. 标题栏

高度 44 px，底部 1 px `Border`，背景 `Paper`。

- 品牌：左 16 px；24 × 24 圆角 7 px App icon；品牌名 15 px / 650，和图标间距 9 px。
- 文件名：以窗口为基准居中（绝对定位在 50%）；14 px / 600；最大宽度 `min(380, width - 960)`；1200 px 下实际约 240 px；超长省略。
- dirty dot：6 × 6 圆点，间距 7 px，`Caution`。
- 右侧动作，右对齐，顺序固定：
  1. 视图胶囊：编辑 / 双栏 / 预览
  2. 分隔线 1 × 18，左右 6 px
  3. 导出 HTML
  4. 主题
  5. 语言 `EN` / `中`
  6. 设置
  7. 关于
  8. 分隔线
  9. 最小化 / 最大化 / 关闭
- 视图胶囊：`SurfaceAlt` 背景，圆角 8，padding 2，按钮 30 × 30、间距 1；选中 `Coral` 实底 + `OnCoral` 图标。
- 动作按钮：34 × 34，圆角 8，图标 17 px。
- 窗口按钮：46 × 44，图标 14 px；关闭 hover 使用系统红。
- 主题图标表示“点一下会切到的状态”：浅色显示 moon，深色显示 sun。

## 3. 侧栏

宽度 240 px；`SurfaceAlt`；右边 1 px `Border`。

### 头部

- 标题行高 40 px，左 16、右 10。
- “文件”标签 11 px / 650 / 字距 0.14em / `InkTertiary`。
- 三个 28 × 28 按钮，图标 16 px，间距 4：
  - `file-plus`：打开文件
  - `folder-open`：打开文件夹
  - `rotate-cw`：刷新
- 文件夹行高 30 px，左 16，folder 图标 14 px，文字 13 px。
- 标签组：`Paper` 背景，圆角 8，padding 3，tab 高 26；选中 `Surface`。

### 文件列表

- 行高 32 px，左右 9，圆角 7。
- 文件/文件夹图标 15 px，间距 8；文字 13 px。
- 选中 `CoralSoft` + coral 图标；hover `SurfaceHover`。

### 最近文件

- 底部区域上边框 1 px，padding 6 / 8。
- 按钮高 34，左右 8，圆角 8，整行可点。
- history 图标 16 px，和 12.5 px 标签间距 9 px，垂直居中。
- chevron 13 px，右对齐；打开时旋转 -90°。
- 弹层 272 px，位于按钮上方 8 px，圆角 11，`Surface` + `BorderStrong`，padding 6。
- 头部 10.5 px：“最近文件” + 数量。
- 每项最小 40 px、两行：文件名 12.5 px，父目录 10.5 px tertiary；左侧 15 px file 图标；hover `SurfaceHover`。

## 4. 内容区

- 左右各 50%，中间 1 px 分隔线；拖动热区 8 px。
- 编辑器 padding 20 / 24；代码 12.5 px / 1.92 行高。
- 预览 padding 28 / 40；标题 32 px / 1.22；正文 15 px / 1.8；h2 19 px。
- 图片舞台固定 380 px 高，圆角 12，`BorderStrong` 边框；图片 `Uniform`，占位符同高；异步解码只换内容，不改块高。
- 状态栏 28 px，11.5 px；左侧状态点 6 px，右侧统计和视图模式。

## 5. 图标

- 统一 24 × 24 viewBox；线性；stroke 1.6；round cap / join；无填充。
- 显示尺寸：
  - 标题栏动作 17 px
  - 视图切换 16 px
  - 侧栏动作 16 px
  - 文件列表 15 px
  - 最近文件 16 px
  - 窗口控制 14 px
- 新增：
  - `IconFilePlus`：打开文件
  - `IconFolderOpen`：打开文件夹
  - `IconHistory`：最近文件
  - `IconFolder` / `IconDocument`：文件列表
- 所有图标放在确定热区中心，不靠不对称 margin 做视觉偏移。

## 6. 深色主题

深色沿用现有主题 token，只调整 `InkTertiary`：

| Token | Light | Dark |
| --- | --- | --- |
| `Paper` | `#F1EEE7` | `#13171C` |
| `Surface` | `#FBFAF7` | `#1C222A` |
| `SurfaceAlt` | `#F6F2EB` | `#202831` |
| `EditorBackground` | `#EAE5DC` | `#0F1318` |
| `Border` | `#E0D9CD` | `#2C343E` |
| `BorderStrong` | `#C7BEB0` | `#43505D` |
| `Ink` | `#1D232C` | `#F3EFE6` |
| `InkSecondary` | `#69645C` | `#ABA49A` |
| `InkTertiary` | `#6F665A` | `#9A9288` |
| `Coral` | `#E3563B` | `#FF6B4E` |
| `CoralSoft` | `#FFF3EF` | `#2A1D1A` |
| `OnCoral` | `#FFFFFF` | `#1A0E0B` |
| `Teal` | `#2E6F63` | `#69B3A4` |

- 不用纯黑；最低层是 `#0F1318`。
- 深色窗口外框、标题栏和状态栏边框统一 `#2C343E`。
- 选中态 `CoralSoft` 底 + coral 图标；视图胶囊选中仍用实底 coral。
- `InkTertiary` 浅色对 `Paper` 约 4.87:1，深色对 `SurfaceAlt` 约 4.85:1。
- ToolTip 用 Fluent 默认样式，不自定义。
- 深浅色只换 token，尺寸、间距、图标、热区完全一致。

## 7. 响应式

- ≥ 1080 px：标题可见；1200 px 下可用宽度约 240 px。
- 980–1079 px：隐藏文档标题。
- < 980 px：侧栏 220 px。
- < 820 px：侧栏 200 px；状态栏隐藏词数/字符数。
- 导出 HTML < 780 px 隐藏；GitHub < 840 px 隐藏。

## 8. 验收

1. 1200 × 800 浅色、深色截图与稿对照，主要边界误差 ≤ 1 px；字体和原生窗口差异允许 1–2 px。
2. 文件名中心与窗口中心偏差 ≤ 1 px（有自动化测试）。
3. 最近文件图标是 history；16 px 图标与 12.5 px 标签中心偏差 ≤ 1 px。
4. 侧栏三个动作按钮 28 × 28、图标 16 px，右边缘对齐。
5. 标题栏动作 34 × 34，窗口按钮 46 × 44。
6. 深色 token 下层级、hover、选中态正确。
7. 主题切换、ToolTip、最近文件、文件夹选择不崩溃。
8. `dotnet test` 全绿（Core 60 + App 18 = 78）。
