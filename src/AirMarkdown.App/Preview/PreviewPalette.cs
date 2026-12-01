using Avalonia.Media;
using AirMarkdown.App.Services;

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
    RemoteImageLoader RemoteImages)
{
    public string HtmlHint => Language == "zh-CN"
        ? "内联 HTML 未渲染，按文本显示。"
        : "Inline HTML is shown as text, not rendered.";

    public string RemoteImageHint => Language == "zh-CN" ? "远程图片不加载" : "Remote images are not loaded";

    public string LoadingRemoteImageHint => Language == "zh-CN" ? "正在加载远程图片…" : "Loading remote image…";

    public string RemoteImageFailedHint => Language == "zh-CN" ? "远程图片加载失败" : "Could not load the remote image";

    public string MissingImageHint => Language == "zh-CN" ? "找不到图片" : "Image not found";
}
