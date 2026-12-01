# Changelog

## 0.1.0 - 2026-12-01

首个可运行版本。

### Added

- 打开 `.md` / `.markdown` / `.mdown` / `.mkd`：命令行、拖放、文件选择器、最近 10 个文件。
- 文件夹侧栏：自然排序、`F5` 刷新、大纲标签、最近文件弹层。
- 侧栏「打开文件」按钮：直接选单个 Markdown 文件；「打开文件夹」保持独立。
- AvaloniaEdit 编辑器：Markdown 高亮、软换行、Tab 缩进、查找替换、行号开关。
- 自建预览：GFM 子集、代码高亮、表格、本地图片、任务列表、引用、嵌套列表、链接。
- 编辑 / 双栏 / 预览三态；分隔条 25%–75%；专注模式。
- 原子保存、编码与换行保留、外部修改检测、未保存确认、5 秒草稿、崩溃草稿恢复。
- 单文件 HTML 导出：内联 CSS、小图片 base64、无脚本；远程图片不下载，保留占位符。
- 中英即时切换；浅色 / 深色 / 跟随系统。
- 远程图片通过 HTTPS 加载并按 URL 内存缓存；GitHub raw 若在文档附近有同名本地仓库，优先读本地副本。
- Windows 文件夹选择使用 shell `SHBrowseForFolder`，绕开 Avalonia `StorageProvider` 在 NativeAOT 下取消后重开的 `InvalidCastException`。
- 最近文件改为自绘 `Popup`，避开 `MenuFlyout` 在 NativeAOT 下的 `InvalidCastException`。
- 主题切换移到后台应用；移除自定义 `ToolTip` 样式，避免 ToolTip 打开时崩溃。
- 本地 `error.log`：记录未处理异常、未观察 Task 异常和 UI 线程异常；AOT 堆栈带方法名。
- 视觉重构：
  - App icon A · `M↓`，标题栏、窗口图标、任务栏和图标资源一致。
  - 文件名以整个窗口居中。
  - 侧栏顺序：打开文件 / 打开文件夹 / 刷新；28 × 28 热区、16 px 图标。
  - 图标对齐修正：侧栏三个动作使用固定 24 viewBox 方形画布 + 4 px 间距；刷新改为 rotate-cw；设置改为齿轮；最小化/最大化/关闭共享同一中心线，最小化用水平线而不是零高度 Path。
  - 最近文件使用 history 图标；272 px 两行弹层。
  - 标题栏动作 34 × 34，视图胶囊 30 × 30，窗口按钮 46 × 44。
  - 深色主题只换 token；`InkTertiary` 浅色 `#6F665A`、深色 `#9A9288`，小字对比度约 4.9:1。
  - 图片固定 380 px 展示舞台，异步加载不改变块高度。
- 滚动同步：编辑器滚动驱动预览；手动滚轮或拖动滚动条时暂停同步，不再被拉回。
- 单实例路径转发；`--version`、`--help`、`--bench=startup|open|render`。
- Windows x64 NativeAOT 产物；`tools/bench.ps1`、`tools/snap.ps1`；xUnit 测试 78 个。
- 中文输入法预编辑包装客户端与下划线浮层，附渲染测试。

### Known issues

- 冷启动首窗实测 391 ms（10 次中位数），未达到 300 ms 目标。
- 1.38 MB 文档首屏 644 ms，超过 50 块内 250 ms 预算；解析 98.2 ms 达标。
- 中文输入法的六项手工矩阵未跑完。
- 只构建并启动验证 Windows x64；macOS、Linux、Windows arm64 未验证。
- 本地验证不生成 MSIX；Store 包未 WACK、未安装验证。
- 便携版未签名、未公证；SmartScreen 会拦一次。
- 没有标签页、PDF 导出、打印、云同步、账号、协作、遥测、插件、移动端或 Web 版。
- 不做 WYSIWYG；不渲染内联 HTML；不做脚注、定义列表、数学公式、Mermaid、YAML front matter 专门排版。
- 侧栏固定 240 px，不能拖动；不能跨块选择；没有文件系统监听。
- 超过 10 MB 只读打开；1 MB 以上可能明显变慢。
- 图片按 380 px 高展示舞台完整显示，可能留白。
