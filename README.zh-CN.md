<div align="center">

# AirMarkdown

[English](README.md) | **中文**

[![CI](https://img.shields.io/github/actions/workflow/status/RyzenWang/AirMarkdown/build.yml?branch=main&label=CI)](https://github.com/RyzenWang/AirMarkdown/actions/workflows/build.yml)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![Avalonia 12.2](https://img.shields.io/badge/Avalonia-12.2-8B5CF6)](https://avaloniaui.net/)
[![License: MIT](https://img.shields.io/badge/license-MIT-3DA639)](LICENSE)
[![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-E05D44)](https://github.com/RyzenWang/AirMarkdown/releases/latest)

打开一个文件夹，写一个 `.md`，存回原处。

</div>

源码与预览分栏；不做所见即所得。文档引用的远程图片按需通过 HTTPS 加载；应用不检查更新、不上报遥测、不需要账号。

![AirMarkdown 浅色界面](docs/images/mainwindow.png)

![AirMarkdown 深色界面](docs/images/mainwindow-dark.png)

这是 0.4.2，一个可以日常试用的早期版本。它不追求替代 Typora，先把启动、体积、Markdown 源码编辑和远程图片预览做好。

## 下载与运行

当前版本是 0.4.2，Windows x64 便携包为：

```text
AirMarkdown-0.4.2-win-x64.zip
```

0.4.2 对应 `v0.4.2` 标签；在 x64 Visual Studio Build Tools 环境中用 `pwsh packaging/scripts/pack.ps1 -Rid win-x64` 在本地构建，脚本也会在 `artifacts/` 下生成 `SHA256SUMS.txt`。上一版是 [v0.4.1 Release](https://github.com/RyzenWang/AirMarkdown/releases/tag/v0.4.1)，对应 0.4.1。

解压后运行 `AirMarkdown.exe`。便携版不注册文件关联，也不会抢占 `.md` 的默认程序。本地验证只打这个 zip；MSIX 只在提交 Microsoft Store 时由 `store.yml` 构建，本地打包脚本不生成。

包未签名，Windows SmartScreen 首次运行会拦一次。确认来源后选「更多信息 → 仍要运行」。

macOS、Linux、Windows arm64 的产物没有在本地构建或启动验证，因此不在发布里。

## 0.4.2 能做什么

- 打开 `.md` / `.markdown` / `.mdown` / `.mkd`：命令行、拖放、文件选择器、最近 10 个文件。
- 文件夹侧栏：只列 Markdown 文件和子文件夹，自然排序（`ch2` 排在 `ch10` 前）；子树内任意变化自动刷新，`F5` 强制刷新。子文件夹展开状态会记住，当前文件所在的目录链自动展开；筛选会搜索折叠目录里的文件并保留其祖先目录。文件夹名旁的向上箭头、空文件夹里的按钮、`Alt+Up` 和命令面板都能返回上级文件夹。
- 编辑器：Markdown 高亮、软换行、4 空格缩进、撤销 / 重做、查找替换、可选紧凑行号、字号。
- 预览：标题、段落、强调、删除线、行内代码、围栏与缩进代码、引用、嵌套列表、任务列表、表格、链接、本地图片、自动链接、分隔线。
- Markdown 扩展：YAML front matter 可折叠元信息卡片、脚注（支持多段和列表，预览和导出都有回链）、定义列表（支持嵌套块）、GitHub alerts（`> [!NOTE]`）、标题锚点与 `#链接` 跳转，`Ctrl+Shift+T` 插入或更新目录。
- 数学公式与 Mermaid：行内 `$...$`、块级 `$$...$$` 与 `math` / `latex` / `tex` 围栏由 CSharpMath 离线排版；`mermaid` 围栏由 Mermaider 渲染为 SVG，支持流程图、序列图、类图、状态图、ER 图、甘特图、饼图等 24 类图表。渲染失败时回退显示源码。
- 行内扩展：`==高亮==`、`^上标^`、`~下标~`、`++插入++`、`:smile:` Emoji 短代码。
- 任务列表的勾选框可以直接点、也可以用键盘操作，改动会写回源码里的 `[ ]` / `[x]`。
- 本地图片支持相对路径、绝对路径和 `file://`；`{width=… height=… align=…}` 控制尺寸（像素或百分比），包在链接里的图片可以点击。
- `Ctrl+Shift+A` 复制光标所在标题的锚点。
- 编辑栏提供加粗 / 斜体 / 删除线、行内代码、链接、标题、列表、引用、任务、表格、图片和分隔线；列表里按 Enter 自动续行。
- 侧栏可以新建、重命名和删除当前文件夹里的文件；选中文件后 F2 重命名、Delete 删除。
- YAML front matter 可以按字段编辑；生成的目录会随标题变化自动更新；图片 title（`![alt](src "图注")`）会显示为图注。
- 行内 `<mark>`、`<sub>`、`<sup>`、`<kbd>`、`<u>`、`<s>` 在预览和导出里渲染；其他内联 HTML 仍按源码显示。
- 多标签：每个标签保留自己的撤销历史、光标和滚动位置；重复打开同一文件会切到已有标签。
- 编辑 / 双栏 / 预览，`Ctrl+E` 循环；分隔条 25%–75%，双击复位。
- 剪贴板是图片时，`Ctrl+V` 会在文档旁写入 `assets/pasted-<时间戳>.png` 并插入链接；拖入图片文件也会按同样方式插入。
- 保存：原子写；保留原编码与换行；外部修改提示；未保存提示；每 5 秒草稿；崩溃草稿恢复。
- 文件在编辑器外被改动且缓冲区干净时自动重载；有未保存内容时保留编辑。
- 单文件 HTML 导出：内联 CSS，小图片 base64（可在设置里改为内嵌全部图片），语义化嵌套列表、脚注及回链、定义列表、alerts、标题 id、图片尺寸，数学公式与 Mermaid 按亮 / 暗主题内嵌，无脚本。
- grid table 和多行单元格；`Alt+Enter` / `Alt+Backspace` 增删行，`Alt+Right` / `Alt+Left` 增删列，`Alt+A` 切换对齐。
- 从浏览器粘贴 HTML 时会把标题、强调、链接、代码块和列表转换成 Markdown。
- 标题通用属性 `{#custom-id .class}`、缩写定义（`*[HTML]: ...`）、citation（`""...""`）、figure（`^^^` 块）和 smart punctuation（引号、破折号、省略号）。
- `Ctrl+P` 用默认浏览器打开打印 / PDF 视图。
- 代码高亮覆盖 26 种语言，包括 YAML、TOML、Rust、Go、Java、Kotlin、Swift、PHP、Ruby、C/C++、PowerShell、diff。
- 中英即时切换；浅色 / 深色。
- 预览里的链接左键打开：http/https/mailto 交给系统浏览器，相对路径的 Markdown 文件在应用内打开，其他相对文件交给系统程序，`#锚点` 滚动到对应位置。
- 第二次启动会把文件路径转给已运行的窗口。
- B「清透晴空」视觉刷新：蓝色渐变点色、悬浮侧栏与主卡、居中的命令入口，整体层级更克制清晰。
- 顶栏精简为侧栏开关、视图切换和「更多」：更多菜单按组展示带图标的功能项和快捷键，语言 / 主题可展开选择并显示当前值，最小窗口高度下可滚动。
- 命令面板（`Ctrl+Shift+P`）覆盖文件、最近文件和命令；文件夹搜索（`Ctrl+Shift+F`）在 Markdown 间查找并跳到对应行。
- 侧栏统一为 文件 / 大纲 / 最近 / 搜索：可折叠、可拖动调宽、筛选文件、展开或折叠子文件夹，支持新建/重命名/删除文件和文件夹，并可把文件拖到文件夹上移动。新建文件夹也可从命令面板使用。
- 格式条按段落样式、文字、插入分组；选中文字会浮出紧凑格式条；在行首输入 `/` 打开插入菜单。
- 查找条支持区分大小写、全词、正则、仅选区、替换、全部替换与匹配计数。
- 标签可拖动排序、中键关闭，也能“关闭其他标签”；下次启动会恢复打开的标签及光标、滚动位置。
- 专注写作（`F11`）隐藏周围界面、光标行居中并高亮当前段落，`Esc` 退出；预览页头显示阅读进度，图片点击放大，代码块仍可一键复制。
- 本地历史为每个文件保留最多 20 个快照，标注保存、保存前、外部覆盖前等来源；右侧显示「当前 → 快照」行级差异，恢复时在新标签打开而不覆盖当前内容；保存前与覆盖外部修改前会自动补留去重快照；自动保存可选；状态条显示保存时间。
- 预览文本可以跨段落、标题、列表项和代码块拖拽选择，`Ctrl+C` 按阅读顺序复制；设置可让预览代码块自动换行。
- 设置窗口采用 760×720 无边框无最小化窗口：左侧「外观 / 编辑器 / 行为」分类栏，右侧只显示当前分类。外观页包含主题、界面语言、高对比度、减少动效、自定义快捷键和即时生效提示；编辑器页提供带 −/+ 的字号与行高步进器、实时预览以及编辑器/预览开关；行为页包含自动保存、会话恢复、HTML 图片内嵌和本地草稿。快捷键编辑器可录制、重置或清除核心命令的快捷键，并检查冲突；格式和表格快捷键保留为固定键位；所有可见的快捷键提示都跟随当前绑定。
- 开始页合并了拖放、打开按钮、最近文件和快捷键提示。

## 快捷键

| 按键 | 动作 |
| --- | --- |
| `Ctrl+O` / `Ctrl+Shift+O` | 打开文件 / 文件夹 |
| `Alt+Up` | 返回上级文件夹 |
| `Ctrl+T` / `Ctrl+N` | 新建标签 |
| `Ctrl+Tab` / `Ctrl+Shift+Tab` | 下一个 / 上一个标签 |
| `Ctrl+S` / `Ctrl+Shift+S` | 保存 / 另存为 |
| `Ctrl+W` | 关闭标签 |
| `Ctrl+F` / `Ctrl+H` | 查找 / 替换 |
| `Ctrl+Shift+F` | 在文件夹中搜索 |
| `Ctrl+Shift+P` | 命令面板 |
| `Ctrl+P` | 在浏览器中打开打印 / PDF 视图 |
| `F3` / `Shift+F3` | 下一个 / 上一个匹配 |
| `Ctrl+E` | 编辑、双栏、预览 |
| `Ctrl+B` / `Ctrl+I` | 粗体 / 斜体 |
| `Ctrl+K` / `Ctrl+Shift+K` | 链接 / 代码块 |
| `Tab` / `Shift+Tab` | 缩进 / 反缩进 |
| `Ctrl+=` / `Ctrl+-` / `Ctrl+0` | 编辑器字号 |
| `Ctrl+Shift+L` | 切换语言 |
| `Ctrl+Shift+T` | 插入或更新目录 |
| `Ctrl+Shift+A` | 复制标题锚点 |
| `Ctrl+1` … `Ctrl+6` | 标题级别 |
| `Ctrl+Shift+8` / `Ctrl+Shift+7` | 无序 / 有序列表 |
| `Ctrl+Shift+Q` | 引用 |
| `Ctrl+Shift+X` | 任务列表 |
| `Ctrl+Shift+H` | 分隔线 |
| `Ctrl+Shift+C` | 行内代码 |
| `Ctrl+Shift+I` | 插入图片 |
| `Ctrl+Shift+M` | 插入表格 |
| `F5` | 刷新侧栏 |
| `F11` / `Esc` | 聚焦预览 / 退出 |
| `F1` | 快捷键列表 |

表中的核心命令可在「设置 → 自定义快捷键…」中重新绑定；格式、表格编辑和文本编辑快捷键固定保留。

## 构建

需要 .NET SDK 10.0.404 或更新的 10.0.x。仓库锁定 `10.0.404` 并设置 `rollForward: latestFeature`，因为更早的 10.0.x 会解析到带已知漏洞（NU1903）的 NativeAOT 编译器。

```powershell
dotnet restore
dotnet build -c Release
dotnet test -c Release
dotnet run --project src/AirMarkdown.App/AirMarkdown.App.csproj
```

### NativeAOT

在 Windows 上先进入 x64 Visual Studio Build Tools 环境，再发布：

```powershell
cmd /c "call ""C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\VC\Auxiliary\Build\vcvars64.bat"" && dotnet publish src/AirMarkdown.App/AirMarkdown.App.csproj -c Release -r win-x64 --self-contained true -p:PublishAot=true -p:StripSymbols=true -o artifacts/publish/win-x64"
```

测量：

```powershell
pwsh tools/bench.ps1 -Runs 5 -Mode startup
pwsh tools/bench.ps1 -Runs 5 -Mode open -File path/to/large.md
```

`tools/snap.ps1` 跑 headless 渲染测试并写截图到 `artifacts/screenshots/`；`-Update` 刷新基线。

## 命令行

```text
AirMarkdown.exe [file]
AirMarkdown.exe --version
AirMarkdown.exe --help
AirMarkdown.exe --bench=startup [file]
AirMarkdown.exe --bench=open [file]
AirMarkdown.exe --bench=render [file]
```

`--` 结束选项解析。第一个存在的文件或文件夹生效，其余路径参数忽略。`--help` 在窗口里打开快捷键列表，不写控制台。基准输出 `key=value` 行并以 0 退出；失败输出 `error=...` 并以 1 退出。

## 性能

Windows 10 19045，Intel Xeon E5-2697 v4（8 核），32 GB，NativeAOT，0.4.2 本机构建。完整方法与原始记录见 [性能](docs/performance.zh-CN.md)。

| 项 | 实测 | 预算 | 结果 |
| --- | ---: | ---: | --- |
| 冷启动首窗（空状态，5 次中位数） | 430 ms | ≤ 300 ms | 未达标 |
| 示例文档首屏（`--bench=startup`，104 块，5 次中位数） | 570 ms | ≤ 250 ms（≤ 50 块） | 见说明 |
| 压力文档打开（`--bench=open`，1.66 MB，40,000 块） | 解析 768 ms | 解析 ≤ 200 ms | 未达标 |
| 空状态峰值工作集 | 138 MB | ≤ 150 MB | 达标 |
| win-x64 便携 zip | 24.05 MiB | ≤ 25 MiB | 达标 |
| 键入到预览 P95 | 未测量 | ≤ 80 ms | 未测量 |
| 1 MB 文档滚动 | 未测量 | ≥ 55 fps | 未测量 |

以上是 0.4.2 完成后的实测，机器与 [性能](docs/performance.zh-CN.md) 中 0.1 的行相同；0.2 的 Ryzen 数据保留在该文档里作对照。250 ms 的首屏预算原本只针对 50 块以内的文档；示例 104 块、压力文档 40,000 块，所以首屏只报告数字，不按回归判定。

这些数字来自一台机器，不是承诺。没测过的格子写「未测量」，而不是填估算值。

## 崩溃日志

未处理异常、被放弃的 Task 上观察到的异常，都会带时间戳和托管堆栈追加到 `%APPDATA%\AirMarkdown\error.log`。文件从不上传；反馈问题时请直接附上它，而不是只描述崩溃。

## 已知限制

- 不做所见即所得；源码与预览按设计分开。
- 数学公式由 CSharpMath 排版，覆盖常用 TeX，冷门 LaTeX 命令可能无法渲染；Mermaid 由 Mermaider 的纯 .NET 渲染器生成 SVG，覆盖 24 类常用图表，不保证所有 Mermaid 语法。渲染失败或不支持的公式 / 图表会回退显示源码。
- 内联 HTML 只渲染 `mark`、`sub`、`sup`、`kbd`、`u`、`s` / `del` 子集，其余按文本显示；HTML 注释会隐藏。
- 标签只有一个组：不能把标签拆到多个编辑组；标签可拖动排序，启动时会恢复上次会话。
- 侧栏可折叠、可拖动调宽，但不能停靠到右侧。
- 没有内置 PDF 导出（`Ctrl+P` 用浏览器打开打印视图）；没有云同步、账号、协作、遥测、崩溃上报、更新检查、插件、移动端或 Web 版。
- 远程图片通过 HTTPS 下载。GitHub raw 地址如果指向文档附近的本机同名仓库，会先读本地副本（离线镜像）；否则联网获取。失败时预览保留带 URL 的占位符。HTML 导出不下载远程图片，也保留占位符。
- 超过 10 MB 的文件只读打开。
- 1 MB 以上的文档可能明显变慢；见上表。
- 输入法预编辑客户端和下划线浮层已实现；Windows / Linux / macOS 的六项手工输入法矩阵还没跑完。反馈时请附平台、输入法和步骤。
- Windows 便携版未签名，没有文件关联。
- 本地图片支持相对路径、绝对路径和 `file://`；`http/https` 图片会下载。
- 高对比度是叠加在浅色 / 深色之上的选项，不是单独色板。

## 数据与隐私

- 远程图片是唯一的网络功能。没有遥测、没有更新检查、没有账号、没有后台同步，也不写注册表。应用只在捕获到崩溃时写设置、草稿、导出文件和本地 `error.log`。
- 设置：`%APPDATA%\AirMarkdown\settings.json`
- 草稿：`%LOCALAPPDATA%\AirMarkdown\drafts\`
- 导出：自选位置。
- `AIRMARKDOWN_SETTINGS_DIR` / `AIRMARKDOWN_DRAFTS_DIR` 可覆盖上述目录，供测试和便携运行使用。
- `AIRMARKDOWN_PROFILE=1` 会把启动阶段耗时写到 `%TEMP%\airmarkdown-profile.log`。

## 文档

- [架构](docs/architecture.zh-CN.md)
- [Markdown 支持矩阵](docs/markdown-support.zh-CN.md)
- [示例文档](tests/Assets/sample.md)：所有支持的 Markdown 元素都在一个文件里，可以直接打开对照
- [性能](docs/performance.zh-CN.md)
- [打包与发布](docs/shipping.zh-CN.md)
- [视觉交互规格](docs/design/ui-v0.2-spec.md)
- [第三方声明](THIRD-PARTY-NOTICES.md)

## 许可证

MIT。第三方组件与字体见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
