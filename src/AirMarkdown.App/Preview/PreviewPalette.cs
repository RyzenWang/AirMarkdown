using Avalonia.Media;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;

namespace AirMarkdown.App.Preview;

/// <summary>Theme brushes and fonts resolved once per preview rebuild.</summary>
public sealed record PreviewPalette(
    IBrush Ink,
    IBrush InkSecondary,
    IBrush InkTertiary,
    IBrush Coral,
    IBrush Teal,
    IBrush Caution,
    IBrush Border,
    IBrush BorderStrong,
    IBrush Surface,
    IBrush SurfaceAlt,
    IBrush CodeBackground,
    FontFamily UiFont,
    FontFamily MonoFont)
{
    public static PreviewPalette Create() => new(
        ThemeResources.Brush("Ink", Color.Parse("#1D232C")),
        ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
        ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
        ThemeResources.Brush("Coral", Color.Parse("#E3563B")),
        ThemeResources.Brush("Teal", Color.Parse("#2E6F63")),
        ThemeResources.Brush("Caution", Color.Parse("#B26B1F")),
        ThemeResources.Brush("Border", Color.Parse("#E0D9CD")),
        ThemeResources.Brush("BorderStrong", Color.Parse("#C7BEB0")),
        ThemeResources.Brush("Surface", Color.Parse("#FBFAF7")),
        ThemeResources.Brush("SurfaceAlt", Color.Parse("#F6F2EB")),
        ThemeResources.Brush("CodeBackground", Color.Parse("#FBFAF7")),
        ThemeResources.Font("UiFont", FontFamily.Default),
        ThemeResources.Font("MonoFont", FontFamily.Default));
}

public sealed record PreviewContext(
    PreviewPalette Palette,
    string? DocumentDirectory,
    string Language,
    Action<string> OnLink,
    Action<string> OnCopy,
    Action<MarkdownBlock> OnToggleTask,
    Action<MarkdownBlock> OnEditFrontMatter,
    bool ReadOnly,
    RemoteImageLoader RemoteImages,
    LocalImageLoader LocalImages,
    Action<IImage>? OnImageZoom = null,
    bool WrapCodeBlocks = false)
{
    public string HtmlHint => Language == "zh-CN"
        ? "内联 HTML 未渲染，按文本显示。"
        : "Inline HTML is shown as text, not rendered.";

    public string FrontMatterLabel => Language == "zh-CN" ? "前置元数据" : "Front matter";

    public string FrontMatterSummary(int lines) => Language == "zh-CN"
        ? $"{FrontMatterLabel} · {lines} 行"
        : FrontMatterLabel + " · " + lines + (lines == 1 ? " line" : " lines");

    public string FootnotesLabel => Language == "zh-CN" ? "脚注" : "Footnotes";

    public string AlertLabel(AlertKind kind) => Language == "zh-CN"
        ? kind switch
        {
            AlertKind.Note => "注意",
            AlertKind.Tip => "提示",
            AlertKind.Important => "重要",
            AlertKind.Warning => "警告",
            AlertKind.Caution => "小心",
            _ => "注意"
        }
        : kind switch
        {
            AlertKind.Note => "NOTE",
            AlertKind.Tip => "TIP",
            AlertKind.Important => "IMPORTANT",
            AlertKind.Warning => "WARNING",
            AlertKind.Caution => "CAUTION",
            _ => "NOTE"
        };

    public string TaskToggleHint => Language == "zh-CN" ? "点击切换完成状态" : "Toggle the task";

    public string RemoteImageHint => Language == "zh-CN" ? "远程图片不加载" : "Remote images are not loaded";

    public string LoadingRemoteImageHint => Language == "zh-CN" ? "正在加载远程图片…" : "Loading remote image…";

    public string RemoteImageFailedHint => Language == "zh-CN" ? "远程图片加载失败" : "Could not load the remote image";

    public string MissingImageHint => Language == "zh-CN" ? "找不到图片" : "Image not found";

    public string CopyCodeHint => Language == "zh-CN" ? "复制代码" : "Copy code";

    public string EditLabel => Language == "zh-CN" ? "编辑" : "Edit";

    public string MathLabel => Language == "zh-CN" ? "数学公式" : "Math formula";

    public string MermaidLabel => Language == "zh-CN" ? "Mermaid 图表" : "Mermaid diagram";

    public string MathRenderFailedHint => Language == "zh-CN"
        ? "数学公式无法渲染，显示 TeX 源码。"
        : "Could not render this formula; showing its TeX source.";

    public string MermaidRenderFailedHint => Language == "zh-CN"
        ? "Mermaid 图表无法渲染，显示图表源码。"
        : "Could not render this Mermaid diagram; showing its source.";
}
