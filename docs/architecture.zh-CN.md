# 架构

[English](architecture.md) | **中文**

AirMarkdown 0.4.2 的目标很小：打开一个文件夹，写一个 `.md`，存回原处。所有设计都为这条路径服务，而不是做一个 Markdown IDE。

## 分层

```text
AirMarkdown.sln
├─ src/AirMarkdown.Core        Markdown 解析、块模型、文件读写、设置、草稿、HTML 导出
├─ src/AirMarkdown.App         Avalonia 窗口、编辑器、预览、图标、主题、命令
├─ tests/AirMarkdown.Core.Tests
└─ tests/AirMarkdown.App.Tests
```

`Core` 不引用 Avalonia，可以独立测试。`App` 只做 UI 和交互。

## 文档管线

1. `TextEditor.Text` 变化后，100 ms 去抖。
2. `MarkdownParser` 用 Markdig 解析，按块拍平成 `MarkdownBlock` / `InlineRun`。
3. `BlockDiff` 用前缀/后缀哈希找出变化的块。
4. `ListBox` 只更新变化的块，配合 `VirtualizingStackPanel` 虚拟化。
5. `PreviewFactory` 把块实例化为 Avalonia 控件。

块模型保存 `Start` / `Length` / `Hash` / 标题层级 / 引用深度 / 列表深度 / 表格单元格等字段。预览不复制 Markdown 文本，编辑器仍是唯一数据源。

### Markdown 扩展的拍平

- front matter：Markdig 的 `YamlFrontMatterBlock` 变成一个 `FrontMatter` 块，预览画成元信息卡片，导出时跳过并用 `title:` 作为 HTML 标题。
- 脚注：`FootnoteGroup` 里的每个 `Footnote` 变成 `FootnoteDefinition` 块（编号、正文），正文里的 `FootnoteLink` 变成 `FootnoteRef` 行内；回链忽略。
- 定义列表：`DefinitionList` 拍平成 `DefinitionTerm` 和若干个 `DefinitionItem`，导出时再包回 `<dl>`。
- GitHub alerts：`AlertBlock` 是带类型的引用，拍平时把 `AlertKind` 写到内部所有块上，并用 `AlertStart` / `AlertEnd` 标出首尾，预览据此只画一次标签和左边框。
- 锚点：解析后统一把标题转成 GitHub 风格 slug，重名追加序号；`Outline` 一并保存锚点，供目录和导出使用。
- HTML 注释：块级和行内注释直接丢弃，不进入块模型。
- 行内扩展：上标 / 下标 / 高亮 / 插入线直接拍平成 `InlineRun` 上的布尔标记；Emoji 短代码由 Markdig 转成普通字符。
- 数学：Markdig 的 `MathInline` / `MathBlock` 与 `math` / `latex` / `tex` 围栏拍平成 `InlineKind.Math` / `BlockKind.MathBlock`，由 CSharpMath 在预览和导出时离线排版为 2x PNG；`$$...$$` 独占一段时提升为块级公式。
- Mermaid：`mermaid` 围栏拍平成 `BlockKind.MermaidBlock`；Mermaider 在 Core 生成按主题解析颜色的 SVG，预览由 Svg.Skia 栅格化，导出内嵌亮 / 暗两份 SVG data URI。
- 图片属性：图片后面紧跟的 `{width=… height=… align=…}` 在拍平时从文本里摘出来，挂到图片 run / 块上。
- 嵌套保真：脚注里的额外段落、列表，以及定义项下的列表，都作为 `FootnoteContinuation` / `DefinitionContinuation` 块留在原来的容器里，而不是掉到顶层。
- 导出：`HtmlWriter` 按块顺序维护列表、定义列表、脚注、alert 的打开 / 关闭状态，输出语义化嵌套 `<ul>` / `<ol>`、跨块的 `<li>` / `<dd>` 和脚注回链。

## 文件保存

- `DocumentFile` 检测 BOM、UTF-8 / UTF-16、CRLF / LF。
- 保存先写同目录临时文件，再原子替换；失败时原位写入并保留 `.bak`。
- 10 MB 以上只读打开，避免不可控卡顿。
- `DraftStore` 每 5 秒保存未提交草稿，崩溃后可恢复。
- 设置文件同样原子写；损坏时尝试 `.bak`。

## 远程图片

1. 相对路径按文档目录解析。
2. GitHub raw / blob 地址先用 `LocalImageMirror` 找文档附近同名仓库的本地副本。
3. 其余 `http/https` 图片由 `RemoteImageLoader` 通过 HTTPS 下载，按 URL 内存缓存。
4. 失败保留占位符与 URL；网络请求可取消，20 秒超时，最大 24 MB。

图片统一放入 380 px 高的展示舞台，异步解码只替换内容，不改变块高度，避免滚动中布局跳动。

## 多标签

- 每个标签持有自己的 `TextDocument`，撤销栈、光标和滚动位置随切换保留。
- 窗口字段（`_path`、`_dirty`、编码…）是当前标签的镜像，切换前 `CaptureActiveTab()` 写回。
- 同一文件重复打开切到已有标签；空白未命名缓冲被新文件复用。
- `Ctrl+T` 新建、`Ctrl+W` 关闭、`Ctrl+Tab` 轮换；关闭最后一个标签留一个空标签。

## 图片粘贴与文件监听

- `Ctrl+V`：剪贴板有图片时写入文档旁 `assets/pasted-<时间戳>.png`，插入相对链接；文本走原有粘贴路径。命名规则在 `Core/Files/PastedImage`，可单测。
- `FileChangeWatcher`（Core）：`FileSystemWatcher` + 400 ms 防抖，合并原子保存产生的多次事件；窗口在缓冲干净时静默重载，有未保存内容时保留编辑；保存后 1.5 s 内忽略自身事件。

## 编辑器与预览

- AvaloniaEdit 负责文本编辑、Markdown XSHD 高亮、查找替换。
- 文件名为窗口居中，侧栏顺序固定为打开文件 / 打开文件夹 / 刷新。
- 最近文件使用自绘 `Popup`，避免 Avalonia 12 + NativeAOT 的 `MenuFlyout` 崩溃。
- 滚动同步只监听编辑器滚动事件；用户操作预览时暂停同步，不再抢回滚动位置。
- 预览块按 `PreviewBlockView` 绑定上下文；主题切换时整体重建预览，规避动态资源类型问题。

## 视觉与图标

- App icon A · `M↓`，512 PNG + 多尺寸 ICO。
- 图标统一 24 viewBox、1.6 stroke；标题栏动作 17 px，侧栏/视图 16 px，窗口 14 px。
- 主题 token 在 `Styles/Tokens.axaml`；深色/浅色只换 token。
- `InkTertiary` 浅色 `#6F665A`、深色 `#9A9288`，提高小字可读性。
- 视觉规格见 [design/ui-v0.2-spec.md](design/ui-v0.2-spec.md)。

## 平台

- Windows：自定义标题栏，`WindowDecorations.BorderOnly`；文件夹选择走 shell `SHBrowseForFolder`。
- macOS / Linux：仍走 Avalonia `StorageProvider`。
- 字体：UI 字体优先 `Inter` / 系统 CJK；代码字体内嵌 JetBrains Mono。
- 文件关联只由安装包声明；便携版不写注册表。

## 稳定性与日志

- 主题切换、ToolTip、最近文件、文件夹选择都做过 NativeAOT 实机验证。
- Avalonia `ToolTip` 在 NativeAOT 下打开 Popup 会抛 `InvalidCastException`（悬停标签关闭按钮即可复现），因此所有悬停提示改为窗口内 `Canvas` 气泡 `HoverTip`，不再调用 `ToolTip`。
- 未处理异常、未观察 Task 异常、UI 线程异常写入 `%APPDATA%\AirMarkdown\error.log`，包含方法名。
- 无遥测、无更新检查、无后台服务；远程图片是唯一网络请求。

## 性能与取舍

- AOT + Trim，win-x64 便携包 18.7 MiB。
- 空状态冷启动首窗 162 ms，1.2 MB 文档首屏 277 ms（详见 [performance.zh-CN.md](performance.zh-CN.md)）。
- 没有实现完整 WYSIWYG 或原生 PDF 导出；数学公式与 Mermaid 使用离线纯 .NET 渲染，不执行脚本或请求网络。

## 测试

- Core 193 个：解析、语法扩展（front matter、脚注、定义列表、alerts、锚点、标题通用属性、缩写、citation、figure、注释、行内样式、图片属性、图注 title、内联 HTML 子集、smart punctuation、grid table、数学与 Mermaid）、示例文档覆盖率、文件读写、设置/草稿/快捷键覆盖/目录展开状态、文本与文件夹搜索及递归子树扫描、行级 diff、本地历史快照与去重安全快照、HTML 导出（嵌套列表、脚注回链、数学与 Mermaid 内嵌及回退）、远程图片镜像、自然排序、图片粘贴命名、HTML 粘贴转换、递归文件监听、代码高亮。
- App 74 个：headless 渲染、主题切换（仅浅色/深色）、滚动、最近文件、窄窗口、设置/帮助/关于、标题居中、多标签、扩展块渲染、目录插入/更新与自动刷新、锚点、表格编辑、任务框写回与键盘焦点、链接点击、front matter 字段解析、列表续行与标题命令、悬停提示、过期解析失效、多标签草稿、本地/远程图片缓存上限、窗口级快捷键分发、重新绑定与可见提示一致性、命令面板遮罩关闭、减少动效过渡、关闭时丢弃、可展开目录树扫描及递归筛选和持久化、返回上级文件夹、历史快照新标签恢复、预览跨块选择复制、代码块换行、代码块对比度、设置方案 A 侧栏与数值步进器、紧凑行号栏几何、数学 / Mermaid 预览和主题重建、更多菜单替代顶栏按钮、分组图标项、主题 / 语言子菜单和最小高度滚动，以及弹层透明宿主。
- 共 267 个 xUnit 测试。
- 渲染测试的截图写入 `artifacts/screenshots/`；常规 `dotnet test` 不改工作区。要刷新 `docs/images/mainwindow.png`，先设 `AIRMARKDOWN_UPDATE_DOCS=1` 再跑 App 测试，然后 review 图片再提交。
