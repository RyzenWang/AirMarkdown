# 第三方组件

AirMarkdown 使用以下开源组件。完整许可原文以各项目仓库为准。

| 组件 | 版本 | 许可 | 用途 |
| --- | --- | --- | --- |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | 12.2.0 | MIT | 窗口、控件、渲染、字体 |
| [AvaloniaEdit](https://github.com/AvaloniaUI/AvaloniaEdit) | 12.0.0 | MIT | 源码编辑器、查找替换、XSHD 高亮 |
| [Markdig](https://github.com/xoofx/markdig) | 1.6.0 | BSD-2-Clause | Markdown 解析 |
| [SkiaSharp](https://github.com/mono/SkiaSharp) | 3.119.4 | MIT | Avalonia 的 2D 渲染后端，图片解码 |
| [Skia](https://skia.org/) | 随 SkiaSharp | BSD-3-Clause | 2D 图形 |
| [HarfBuzz](https://github.com/harfbuzz/harfbuzz) | 随 Avalonia | MIT | 文本整形 |
| [ANGLE](https://chromium.googlesource.com/angle/angle) | 随 Avalonia | BSD-3-Clause | Windows OpenGL ES 后端 |
| [Inter](https://github.com/rsms/inter) | 随 Avalonia.Fonts.Inter | OFL-1.1 | 界面字体 |
| [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono) | 2.304 | OFL-1.1 | 编辑器与代码块字体 |
| [.NET](https://github.com/dotnet/runtime) | 10 | MIT | 运行时与 NativeAOT |
| [xUnit](https://github.com/xunit/xunit) | 2.9.3 / 3.2.2 | Apache-2.0 | 测试 |

字体子集：

- `src/AirMarkdown.App/Assets/Fonts/JetBrainsMono-Regular.ttf` 与 `JetBrainsMono-Bold.ttf` 来自 JetBrains Mono 官方发布，按 SIL Open Font License 1.1 分发。
- Inter 通过 `Avalonia.Fonts.Inter` 包内嵌。
