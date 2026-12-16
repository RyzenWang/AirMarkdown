# Changelog

## 0.3.1 - 未发布

- 新增编辑器格式工具栏(加粗/斜体/删除线、行内代码、链接、标题、列表、引用、任务、表格、图片、分隔线)。
- 侧栏支持新建、重命名、删除文件;选中文件后可 `F2` 重命名、`Delete` 删除。
- front matter 卡片支持按键值编辑;目录会随标题自动更新。
- 图片 title(`![alt](src "caption")`)显示为图注,并导出到 `<figcaption>`。
- 支持内联 `<mark>`、`<sub>`、`<sup>`、`<kbd>`、`<u>`、`<s>` / `<del>` 子集。
- 预览里指向 PDF、图片等非 Markdown 文件的相对链接会交给系统默认程序打开。
- 表格支持增删行列（`Alt+Enter` / `Alt+Backspace`、`Alt+Right` / `Alt+Left`）和对齐切换（`Alt+A`），并支持 grid table 与多行单元格。
- 从浏览器粘贴 HTML 会转换成 Markdown（标题、强调、链接、代码块、列表）。
- 标题支持通用属性 `{#id .class}`；缩写定义（`*[HTML]: ...`）、citation（`""...""`）、figure（`^^^`）和 smart punctuation 会转换引号、破折号和省略号；figure 的 caption 作为图片图注导出。
- `Ctrl+P` 在浏览器里打开打印 / PDF 视图；设置里可以选择把全部图片内嵌进 HTML 导出。
- 修复解析进行中继续输入时，旧解析结果可能覆盖新内容并让预览停留在旧文本的问题。
- 预览主图改为带租约的有上限 LRU 缓存：本地/远程图片在后台读取解码、控件卸载时归还，淘汰的位图在最后一个使用者释放后销毁；远程加载的取消不再误删共享缓存；代码块高亮结果也做了缓存。
- 每次编辑只复制一次编辑器文本，解析、统计、自动目录检查和保存共用快照；字数统计移到后台线程计算。
- 草稿改为覆盖所有有未保存修改的标签页，并在内容未变化时跳过写入；草稿和设置写入不再强制刷盘。
- 打开文件改为流式解码，避免大文件同时保留字节数组和字符串；`MarkdownParser` 共享 Markdig 管线、使用流式哈希并支持块级取消。
- 修复窗口最大化后的还原图标形状。
- 移除“跟随系统”主题，只保留浅色和深色；旧设置里的 `System` 自动归为浅色。
- 修复预览里左键点击链接没有打开浏览器的问题（`SelectableTextBlock` 把指针事件标记为已处理后，链接回调收不到事件）。
- README 和 `docs/` 下的四份文档都提供中英两份，并在页首互相链接。

### Tests

- Core 169 个、App 39 个，共 208 个 xUnit 测试。

## 0.3.0 - 2026-12-02

Markdown 扩展、目录、嵌套保真和编辑体验。0.3 包含 0.2 之后的所有工作。

### Added

- YAML front matter：预览渲染成可折叠的元信息卡片；导出忽略正文，`title:` 用作 HTML 标题。
- 脚注：正文里是可点击的上标，文末有“脚注”区；定义支持多段和列表，预览和导出的定义末尾都有 `↩` 回链。
- 定义列表：术语加粗、定义缩进，定义项下可以嵌套列表；导出为 `<dl>` / `<dt>` / `<dd>`。
- GitHub alerts：五种 `> [!NOTE]`；预览带颜色和标签，导出 `<div class="alert">`；alert 里嵌引用不会重复标签。
- 标题锚点：GitHub 风格 slug，重名追加序号；`#链接` 在预览里跳转；`Ctrl+Shift+A` 复制光标所在标题的锚点。
- 目录：`Ctrl+Shift+T` 插入嵌套目录，再按一次更新已有目录（用隐藏的 `<!-- toc -->` 标记定位）。
- 段落内图片按行内缩略图渲染；本地图片支持相对路径、绝对路径和 `file://`。
- 图片尺寸与对齐：`{width=240 height=120 align=center}`，宽度支持像素或百分比。
- 链接包图片：`[![alt](x.png)](url)` 点击打开外层链接；链接 title 在预览里悬停显示。
- 行内扩展：`==高亮==`、`^上标^`、`~下标~`、`++插入++` 和 Emoji 短代码。
- 任务列表勾选框可点击、可键盘操作，直接写回源码里的 `[ ]` / `[x]`。
- 隐藏 HTML 注释；表格单元格里的 `<br>` 渲染为换行。
- 编辑命令：`Ctrl+1`…`Ctrl+6` 标题、`Ctrl+Shift+7/8` 列表、`Ctrl+Shift+Q` 引用、`Ctrl+Shift+X` 任务、`Ctrl+Shift+H` 分隔线、`Ctrl+Shift+C` 行内代码、`Ctrl+Shift+I` 插入图片、`Ctrl+Shift+M` 插入表格；拖拽图片进窗口按相对路径插入链接；列表里回车自动续行。
- 代码高亮 26 种语言，新增 yaml、toml、rust、go、java、kotlin、swift、php、ruby、c、cpp、powershell、dockerfile、ini、diff。

### Changed

- 解析管线加入 `AlertBlocks`、`Footnotes`、`DefinitionLists`、`YamlFrontMatter`、`EmphasisExtras` 其余选项和 `EmojiAndSmiley`。
- 块模型新增 FrontMatter / FootnoteDefinition / DefinitionTerm / DefinitionItem、FootnoteRef，以及 continuation 和图片属性字段；哈希和 diff 覆盖新字段。
- HTML 导出改为语义化嵌套 `<ul>` / `<ol>`（保留起始序号），补上行内 `<mark>` / `<sup>` / `<sub>` / `<ins>`、图片宽高/对齐/链接、脚注回链和 front matter 标题。
- 悬停提示不再使用 Avalonia `ToolTip`，改为窗口内自绘的 `HoverTip` 气泡。
- 版本号 0.3.0，对应 `v0.3` 发布。

### Fixed

- 悬停标签关闭按钮等控件时，Avalonia `ToolTip` 在 NativeAOT 下抛 `InvalidCastException` 导致崩溃；全部提示改用 `HoverTip`。
- alert 里嵌引用会出现空提示块和第二个标签。
- 脚注里的列表和多段文字、定义项下的嵌套列表不再丢失。

### Tests

- Core 155 个、App 29 个，共 184 个 xUnit 测试。
## 0.2.0 - 2026-12-01

多文档、图片粘贴与文件监听。

### Added

- 多标签：每个标签独立持有文档（撤销栈、光标、滚动位置随切换保留）。同一文件重复打开时切到已有标签；空白的未命名缓冲会被新文件复用。`Ctrl+T` 新建、`Ctrl+W` 关闭、`Ctrl+Tab` / `Ctrl+Shift+Tab` 轮换；关掉最后一个标签会留一个空标签。关闭窗口时逐个询问未保存的标签。
- 图片粘贴：`Ctrl+V` 时若剪贴板是图片，写入文档旁的 `assets/pasted-<时间戳>.png` 并插入 `![图片](assets/…)`；文本粘贴保持原有行为，换行统一为 LF。未保存的未命名缓冲会提示先保存。
- 文件监听：`FileChangeWatcher` 防抖合并原子保存产生的事件。文档在磁盘上被改动且本地无未保存内容时自动重载，有未保存内容时保留编辑；侧栏目录变化后自动刷新列表（不需要 `F5`）。
- `AIRMARKDOWN_PROFILE=1` 会把启动阶段耗时写到 `%TEMP%\airmarkdown-profile.log`。

### Changed

- 性能（本机 NativeAOT，5 次中位数）：空状态首窗 171 → 162 ms，1.2 MB 文档首屏 342 → 277 ms，峰值内存 186 → 181 MB。
  - 修复打开文档时防抖计时器重复解析整篇文档的问题。
  - 1 MB 以上文档默认不自动换行（设置仍对较小文档生效），并在状态栏提示。
- `.NET SDK` 最低版本提升到 10.0.404：更早的 10.0.x 会解析到带漏洞（NU1903）的 NativeAOT 编译器。
- 修复 `release.yml` 被 GitHub 拒绝的问题（`shell` 字段不能用表达式；`macos-13` 已下线，改 `macos-15-intel`），此前每次 push 都会产生一条零 job 的失败记录。

### Fixed

- 在侧栏点击当前已打开的文件会重新走一遍打开流程（多标签下会重复开标签）。
- 渲染测试不再改写 `docs/images/mainwindow.png`；刷新文档图需要显式设置 `AIRMARKDOWN_UPDATE_DOCS=1`。

### Tests

- Core 71 个、App 22 个，共 93 个 xUnit 测试。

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
