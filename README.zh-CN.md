# AirMarkdown

打开一个文件夹，写一个 `.md`，存回原处。

源码与预览分栏；不做所见即所得。文档引用的远程图片按需通过 HTTPS 加载；应用不检查更新、不上报遥测、不需要账号。

![AirMarkdown 浅色界面](docs/images/mainwindow.png)

![AirMarkdown 深色界面](docs/images/mainwindow-dark.png)

这是 0.1，一个可以日常试用的早期版本。它不追求替代 Typora，先把启动、体积、Markdown 源码编辑和远程图片预览做好。

## 下载与运行

当前发布物只有 Windows x64 便携包：

```text
AirMarkdown-0.1.0-win-x64.zip
```

解压后运行 `AirMarkdown.exe`。便携版不注册文件关联，也不会设为 `.md` 默认程序；想用「打开方式」关联，需要自己选。本地验证只打这个 zip；MSIX 只在提交 Microsoft Store 时由 `store.yml` 构建，本地打包脚本不生成。

包未签名，Windows SmartScreen 首次运行会拦一次。确认来源后选「更多信息 → 仍要运行」。

macOS、Linux、Windows arm64 的产物还没有在本环境构建与启动验证，因此不在 0.1 的 Release 里。

## 0.1 能做什么

- 打开 `.md` / `.markdown` / `.mdown` / `.mkd`：命令行、拖放、文件选择器、最近 10 个文件。
- 文件夹侧栏：只列 Markdown 文件和子文件夹，自然排序（`ch2` 排在 `ch10` 前），`F5` 刷新。
- 侧栏新增「打开文件」按钮，可以直接选单个 Markdown 文件；「打开文件夹」仍独立。
- AvaloniaEdit 编辑器：Markdown 高亮、软换行、Tab 缩进、查找替换、可选行号。
- 自建预览：GFM 子集、代码高亮、表格、本地图片、任务列表、引用、嵌套列表、链接。
- 编辑 / 双栏 / 预览三态；分隔条 25%–75%；专注模式。
- 保存：原子写；保留 UTF-8 BOM / UTF-16 / CRLF / LF；外部修改提示；未保存确认；每 5 秒草稿；崩溃草稿恢复。
- 单文件 HTML 导出：内联 CSS，小图片 base64，无脚本。
- 中英即时切换；浅色 / 深色 / 跟随系统；coral 焦点环。
- 远程图片通过 HTTPS 加载并做内存缓存；GitHub raw 地址如果指向文档附近的本机同名仓库，优先读本地副本；失败显示带 URL 的占位符。
- 单实例路径转发；`--version`、`--help`、`--bench=startup|open|render`。
- 未处理异常、未观察 Task 异常和 UI 线程异常写入本地 `error.log`，不上传。

## 界面

0.1 的界面按 [视觉交互稿](docs/design/ui-v0.2-spec.md) 实现：

- App icon：**A · M↓**（`M` + 向下箭头），标题栏、窗口图标和安装包一致。
- 文件名以整个窗口居中，不被左侧品牌或右侧动作挤偏。
- 侧栏顺序固定为：打开文件 / 打开文件夹 / 刷新，28 × 28 热区、16 px 图标。
- 最近文件使用 history 图标；弹层 272 px，文件名和父目录两行。
- 标题栏动作 34 × 34，视图胶囊 30 × 30，窗口按钮 46 × 44。
- 深色主题只替换 token，布局不变；`InkTertiary` 提高到约 4.9:1。

## 性能

| 项 | 实测 | 预算 | 结果 |
| --- | ---: | ---: | --- |
| 冷启动首窗（空状态，10 次中位数） | 391 ms | ≤ 300 ms | 未达标 |
| 冷启动首屏（空状态，10 次中位数） | 431 ms | — | — |
| 空状态峰值工作集 | 132 MB | ≤ 150 MB | 达标 |
| 1.38 MB / 6,633 块解析（5 次中位数） | 98.2 ms | ≤ 200 ms | 达标 |
| 1.38 MB 文档首屏 | 644 ms | ≤ 250 ms（50 块内） | 未达标 |
| win-x64 便携包（zip） | 18.7 MiB | ≤ 25 MiB | 达标 |

详细原始记录见 [性能](docs/performance.md)。

## 崩溃日志

路径：

```text
%APPDATA%\AirMarkdown\error.log
```

日志只写本地，不上传。包含时间、上下文和带方法名的托管堆栈；NativeAOT 已开启堆栈名称生成。反馈崩溃时请直接附上这个文件。

## 已知限制

- 冷启动 391 ms，未达到 300 ms 目标；1.38 MB 文档首屏 644 ms，超过 50 块内 250 ms 的预算。
- 中文输入法只完成代码路径与浮层渲染测试；Windows / Linux / macOS 的六项手工矩阵未跑完。
- 只构建并启动验证了 Windows x64；macOS、Linux、Windows arm64 未验证。
- MSIX 只在 Store 提交流程构建；本地验证不生成。便携版不注册文件关联。
- Windows 便携版未签名，SmartScreen 会拦一次。
- 没有标签页、PDF 导出、打印、云同步、账号、协作、遥测、更新检查、插件、移动端或 Web 版。
- 不做 WYSIWYG；不渲染内联 HTML；不做脚注、定义列表、数学公式、Mermaid、YAML front matter 专门排版。
- HTML 导出不下载远程图片，远程图片仍是占位符；预览会下载。
- 侧栏固定 240 px，不能拖动；不能跨块选择；没有文件系统监听。
- 超过 10 MB 的文件只读打开；1 MB 以上可能明显变慢。
- 图片统一放在 380 px 高的展示舞台，按比例完整显示，可能留白。

## 构建

需要 .NET SDK 10 和 Avalonia 12：

```powershell
dotnet build -c Release
dotnet test -c Release
```

本地打包（只生成便携 zip）：

```powershell
pwsh packaging/scripts/pack.ps1 -Rid win-x64
```

AOT 发布需要 Visual Studio 2022 Build Tools（MSVC + Windows SDK）。详细说明见 [打包](docs/shipping.md)。

## 文档

- [架构](docs/architecture.md)
- [Markdown 支持矩阵](docs/markdown-support.md)
- [性能](docs/performance.md)
- [打包与 Store](docs/shipping.md)
- [视觉交互规格](docs/design/ui-v0.2-spec.md)
- [第三方声明](THIRD-PARTY-NOTICES.md)
