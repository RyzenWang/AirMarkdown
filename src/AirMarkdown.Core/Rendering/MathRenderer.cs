using CSharpMath.Atom;
using CSharpMath.SkiaSharp;
using SkiaSharp;

namespace AirMarkdown.Core.Rendering;

/// <summary>An encoded formula plus its CSS-pixel dimensions and baseline descent.</summary>
public sealed record MathImage(
    byte[] Png,
    int PixelWidth,
    int PixelHeight,
    double Width,
    double Height,
    double Descent)
{
    public string DataUri => "data:image/png;base64," + Convert.ToBase64String(Png);
}

/// <summary>
/// Renders TeX with CSharpMath's offline typesetter. No JavaScript engine or web view is
/// involved, so the same renderer works in the preview and in an exported HTML file.
/// </summary>
public static class MathRenderer
{
    public const int MaxSourceLength = 8000;
    public const float DefaultScale = 2f;
    private static readonly object RenderGate = new();

    public static bool TryRender(
        string? latex,
        float fontSize,
        bool displayMath,
        string foreground,
        out MathImage? image,
        out string? error) =>
        TryRender(latex, fontSize, displayMath, foreground, DefaultScale, out image, out error);

    public static bool TryRender(
        string? latex,
        float fontSize,
        bool displayMath,
        string foreground,
        float scale,
        out MathImage? image,
        out string? error)
    {
        image = null;
        error = null;
        var source = latex?.Trim() ?? string.Empty;
        if (source.Length == 0)
        {
            error = "The formula is empty.";
            return false;
        }

        if (source.Length > MaxSourceLength)
        {
            error = "The formula is too long to render.";
            return false;
        }

        if (fontSize <= 0 || scale <= 0)
        {
            error = "The formula size is invalid.";
            return false;
        }

        try
        {
            var color = SKColor.Parse(foreground);
            scale = Math.Clamp(scale, 1f, 4f);
            fontSize = Math.Clamp(fontSize, 8f, 96f);
            lock (RenderGate)
            {
                var painter = new MathPainter
                {
                    LaTeX = source,
                    FontSize = fontSize * scale,
                    TextColor = color,
                    ErrorColor = color,
                    LineStyle = displayMath ? LineStyle.Display : LineStyle.Text
                };
                if (!string.IsNullOrWhiteSpace(painter.ErrorMessage))
                {
                    error = painter.ErrorMessage.Trim();
                    return false;
                }

                var bounds = painter.Measure();
                if (bounds.Width <= 0 || bounds.Height <= 0)
                {
                    error = "The formula produced no visible output.";
                    return false;
                }

                using var stream = painter.DrawAsStream();
                if (stream is null)
                {
                    error = "The formula renderer returned no image.";
                    return false;
                }

                using var buffer = new MemoryStream();
                stream.CopyTo(buffer);
                var pixelWidth = Math.Max(1, (int)bounds.Width);
                var pixelHeight = Math.Max(1, (int)bounds.Height);
                image = new MathImage(
                    buffer.ToArray(),
                    pixelWidth,
                    pixelHeight,
                    pixelWidth / scale,
                    pixelHeight / scale,
                    Math.Max(0, (bounds.Height + bounds.Y) / scale));
                return true;
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }
}
