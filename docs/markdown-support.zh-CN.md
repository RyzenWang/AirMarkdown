# Markdown 支持矩阵（0.4.2）

[English](markdown-support.md) | **中文**

支持范围是“日常写作够用”，不是完整 CommonMark/GFM 实现。

解析用 Markdig，开着的扩展：`EmphasisExtras`（删除线 / 上标 / 下标 / 高亮 / 插入）、`EmojiAndSmiley`、`PipeTables`、`TaskLists`、`AutoLinks`、`AlertBlocks`、`Footnotes`、`DefinitionLists`、`YamlFrontMatter`、`Mathematics`。预览和导出都消费同一套扁平块模型，所以下表的“是”指两边都实现了；“文本”指按普通文本显示、不做专门渲染。

`tests/Assets/sample.md` 覆盖下面列出的所有元素（还有一份测试保证它不遗漏），可以直接在应用里打开对照；改语法时建议同步更新它。

![Markdown 扩展渲染](images/markdown-extensions.png)

## 块

| 语法 | 预览 | 说明 |
| --- | --- | --- |
| ATX 标题 `#`–`######` | 是 | 1–6 级；自动生成锚点，侧栏大纲与目录使用 |
| Setext 标题 | 是 | `===` / `---` |
| 段落 | 是 | 软换行保留；硬换行（行尾两个空格或 `\`）在导出里是 `<br>` |
| 引用 | 是 | 可嵌套，左侧竖线 |
| GitHub alerts `> [!NOTE]` | 是 | 五种：NOTE / TIP / IMPORTANT / WARNING / CAUTION；预览是带颜色和标签的提示框，导出是 `<div class="alert">`；alert 里嵌引用只保留一层标签 |
| 无序 / 有序列表 | 是 | 可嵌套；保留起始序号；紧凑 / 宽松列表有区分；Enter 自动续行 |
| 任务列表 | 是（可点击） | 预览里点勾选框会直接改源码里的 `[ ]` / `[x]` |
| 围栏代码块 | 是 | 语言词法高亮；悬停显示复制按钮 |
| 缩进代码块 | 是 | 纯文本代码块 |
| 表格（管道表） | 是 | 表头、左 / 中 / 右对齐、单元格内行内样式、单元格里的 `<br>` 换行；`Alt+Enter` / `Alt+Backspace` 增删行，`Alt+Right` / `Alt+Left` 增删列，`Alt+A` 切换对齐 |
| grid table | 是 | 支持多行单元格和按列对齐；不支持跨列 |
| figure `^^^` | 是 | 保留图片和 caption；caption 导出为 `<figcaption>` |
| 粘贴 HTML | 是 | 标题、强调、链接、代码块和列表会转换成 Markdown |
| 分隔线 | 是 | `---` / `***` / `___` |
| 图片（整段只有一张图） | 是 | 380 px 展示舞台；支持 `{width=… height=… align=…}`（宽度可用像素或百分比）、链接包裹，以及用图片 title 当图注（`![alt](src "图注")`） |
| 图片（段落内嵌） | 是 | 行内缩略图（默认最高 24 px，可设 width/height）；找不到文件时退回 `▧ alt` 占位 |
| 远程图片 | 是（网络） | 见“图片规则” |
| YAML front matter | 是 | 开头的 `---` 块渲染成可折叠的元信息卡片，可按键值编辑；导出时忽略，`title:` 用作 HTML 标题 |
| 脚注 `[^1]` | 是 | 正文里是可点击的上标，定义在文末“脚注”区；定义可包含多段和列表，预览和导出定义末尾都有回链 |
| 定义列表 | 是 | 术语加粗，定义缩进；定义下可嵌套列表；导出为 `<dl>` / `<dt>` / `<dd>` |
| 内联 HTML | 子集 | `<mark>`、`<sub>`、`<sup>`、`<kbd>`、`<u>`、`<s>` / `<del>` 渲染成样式并导出对应标签；`<br>` 按换行处理；其他标签仍按源码显示并加提示 |
| HTML 块 | 文本 | 不渲染，按源码显示 |
| HTML 注释 `<!-- -->` | 隐藏 | 块级和行内注释都不显示 |
| 数学公式 `$$...$$`、`math` / `latex` / `tex` 围栏 | 是 | 行内 `$...$` 和块级公式由 CSharpMath 离线排版；预览与导出使用 2x PNG，失败时回退显示 TeX 源码 |
| Mermaid `mermaid` 围栏 | 是 | Mermaider 纯 .NET 渲染 SVG，覆盖流程图、序列图、类图、状态图、ER、甘特图、饼图、思维导图等 24 类；预览栅格化并随主题着色，导出内嵌亮 / 暗 SVG |

## 行内

支持：

- 粗体、斜体、删除线、行内代码、链接、参考式链接 `[text][id]`、图片、自动链接（`https://...` 与 `<https://...>`）、脚注引用、缩写定义（`*[HTML]: ...`）、citation（`""...""`）、smart punctuation、转义（`\*`、`\[`）、HTML 实体。
- 上标 `^x^`、下标 `~x~`、高亮 `==x==`、插入线 `++x++`。
- Emoji 短代码 `:smile:`、`:rocket:` 等（转换为对应字符）。
- 行内数学 `$...$`，由 CSharpMath 离线排版。
- 链接 title 解析并显示为悬停提示，导出写入 `<a title="…">`。
- 单个 `*` / `_` 的边界按 Markdig 规则。
- 硬换行与软换行：预览里都换行；导出时软换行是普通换行，硬换行是 `<br>`。

## 数学公式与 Mermaid

- 数学公式由 CSharpMath 排版；它不是完整 LaTeX 实现，冷门宏或环境可能无法渲染，失败时显示 TeX 源码。
- Mermaid 使用 Mermaider 的纯 .NET 解析、布局和 SVG 渲染，覆盖 24 类常用图表，不等同于完整 Mermaid.js；失败或不支持的语言会显示源码。
- 两者都不执行脚本、不依赖浏览器或联网。预览使用 2x PNG；HTML 导出内嵌数学 2x PNG 与 Mermaid SVG，并用 `<picture>` 随 `prefers-color-scheme` 切换亮 / 暗两份。

## 代码高亮

支持：

`csharp / json / javascript / typescript / html / xml / css / bash / python / sql / markdown / yaml / toml / rust / go / java / kotlin / swift / php / ruby / c / cpp / powershell / dockerfile / ini / diff`

其他语言按纯文本显示。高亮是逐语言的简单词法扫描（关键字、字符串、数字、注释、标签、属性），不是完整语法解析。`diff` 按行首 `+` / `-` / `@@` / 文件头着色。

## 图片规则

- 相对路径按文档目录解析；绝对路径和 `file://` URI 也可以读取（只读本地文件）。
- 整段只有一张图时按图片块渲染；段落里的图片按行内缩略图显示。
- `{width=240 height=120 align=center}` 写在图片后面控制尺寸和对齐；宽度可以写像素或百分比（`width=50%`），`align` 支持 left / center / right。
- `[![alt](x.png)](https://example.com)` 点击图片打开外层链接；预览和导出都保留链接。
- `Ctrl+V` 粘贴剪贴板图片：写入文档旁 `assets/pasted-<时间戳>.png`，插入相对链接。
- 拖拽图片文件到窗口：按文档相对路径插入链接。
- `http://` / `https://` 图片：先查本地镜像，没有本地副本时下载。
- GitHub raw / blob 地址会先找本机镜像：文档目录、其父目录或附近同名仓库里的同一路径存在时，读本地文件。这是离线读取，不是网络请求。
- 本机没有镜像的远程图片会下载；失败时显示「远程图片加载失败」占位符与 URL。
- 单文件 HTML 导出不下载远程图片；远程图片输出为占位符。预览会下载。

## 链接规则

- `http://`、`https://`、`mailto:`：交给系统 shell，应用本身不发请求。
- 预览里左键点击链接：http/https/mailto 交给系统浏览器；相对路径 Markdown 和 `#锚点` 保持下面的行为。
- `#标题锚点`：在预览里滚动到对应标题或脚注，并把编辑器光标移到该块。
- 相对路径且目标是 Markdown 文件：在应用内打开（会走未保存确认）；其他相对路径（PDF、图片、Office 文件）交给系统默认程序打开。
- `javascript:` 等非 http/https/mailto 协议：直接忽略。

## 目录与锚点

- 每个标题按 GitHub 风格生成锚点：小写、去标点、空格变 `-`，重名追加 `-2`、`-3`。
- `Ctrl+Shift+T` 在光标处插入嵌套的目录列表；生成的目录带隐藏 `<!-- toc -->` 标记，标题变化时会自动重写；再按一次可立即更新。链接指向这些锚点。
- `Ctrl+Shift+A` 复制光标所在标题的锚点（`#slug`）。
- 导出的 HTML 给每个标题写入 `id`，所以导出文件里的目录链接也能用。

## 编辑命令

| 快捷键 | 动作 |
| --- | --- |
| `Ctrl+1` … `Ctrl+6` | 设为一到六级标题 |
| `Ctrl+Shift+8` / `Ctrl+Shift+7` | 无序 / 有序列表 |
| `Ctrl+Shift+Q` | 引用 |
| `Ctrl+Shift+X` | 任务列表 |
| `Ctrl+Shift+H` | 分隔线 |
| `Ctrl+Shift+C` | 行内代码 |
| `Ctrl+Shift+I` | 插入图片（选文件） |
| `Ctrl+Shift+M` | 插入表格 |
| `Alt+Enter` / `Alt+Backspace` | 增加 / 删除表格行 |
| `Alt+Right` / `Alt+Left` | 增加 / 删除表格列 |
| `Alt+A` | 切换表格列对齐 |
| `Ctrl+P` | 用浏览器打开打印 / PDF 视图 |
| `Ctrl+Shift+T` | 插入或更新目录 |
| `Ctrl+Shift+A` | 复制标题锚点 |

列表项里按 Enter 会续上同样的标记；在空列表项上按 Enter 结束列表。

## 导出

- 单文件 HTML：内联 CSS，无外部字体、无脚本。
- 小于 5 MB 的本地图片嵌入 base64；更大的图片保留相对路径。
- 列表导出为语义化嵌套 `<ul>` / `<ol>`（有序列表保留 `start`），不再是 CSS 缩进。
- 表格、代码 token、引用、任务列表按块级结构输出。
- front matter 不进正文；`title:` 用作 `<title>`。
- 脚注输出为文末 `<section class="footnotes">`，定义带 `id="fn1"`，文末有 `↩` 回到正文引用。
- 定义列表输出为语义化的 `<dl>` / `<dt>` / `<dd>`，定义项里的嵌套列表也在 `<dd>` 内。
- 行内样式输出 `<mark>` / `<sup>` / `<sub>` / `<ins>`；图片输出 `width` / `height` 和对齐 class。
- 数学公式输出内嵌 PNG（亮 / 暗两份），Mermaid 输出内嵌 SVG data URI；渲染失败时输出源码和提示。
- 导出目标是“离线可读”，不是“给文档站当 HTML 模板”。

## 0.4.2 的变化

0.4.2 新增数学公式（行内 `$...$`、块级 `$$...$$` 和 `math` / `latex` / `tex` 围栏）与 Mermaid（`mermaid` 围栏）的离线渲染，覆盖预览主题切换和 HTML 导出的亮 / 暗配色；失败时回退显示源码。

## 0.4.0 的变化

0.4.0 新增格式工具栏、侧栏新建/重命名/删除文件（`F2` / `Delete`）、front matter 键值编辑、目录随标题自动更新、图片 title 图注、内联 HTML 子集、非 Markdown 相对链接自动交给系统程序、表格编辑与 grid table、HTML 粘贴转换、标题 `{#id .class}`、smart punctuation、浏览器打印/PDF 和导出内嵌全部图片选项，以及只保留浅色/深色主题。

0.3 把 v0.2 之后的所有工作合成一个版本：front matter、脚注（多段/列表保真 + 回链）、定义列表（嵌套块）、GitHub alerts、标题锚点与目录（可更新）、复制标题锚点、段落内图片、绝对路径 / `file://` 图片、图片尺寸与对齐（像素/百分比）、链接包图片、行内上下标/高亮/插入线、Emoji 短代码、任务框点击与键盘操作、隐藏 HTML 注释、表格单元格 `<br>`、语义化嵌套列表导出、编辑命令、拖拽图片、列表续行，以及 26 种代码高亮语言。

0.2 新增标签页、图片粘贴、文件监听；0.1 是首个可运行版本。

## 明确不支持

- WYSIWYG 编辑。
- 完整内联 HTML 渲染、脚本（`<br>` 和上面的子集除外）。
- grid table 跨列。
- 原生 PDF 生成、应用内打印（可用 `Ctrl+P` 打开浏览器打印视图）。

## 后续候选（未排期）

只是候选，不是承诺：

- 更完整的数学宏 / LaTeX 环境，以及更多 Mermaid 图表类型。
- 完整内联 HTML 渲染（Avalonia 没有 HTML 渲染器）。
- 原生 PDF 导出（`Ctrl+P` 可用浏览器打印 / 另存 PDF）。
