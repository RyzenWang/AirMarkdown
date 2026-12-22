using System.Globalization;
using System.Text.RegularExpressions;
using Mermaider;
using Mermaider.Models;
using SkiaSharp;
using Svg.Skia;

namespace AirMarkdown.Core.Rendering;

/// <summary>Colors used by a Mermaid diagram; values are literal CSS hex colors.</summary>
public sealed record MermaidPalette(
    string Background,
    string Foreground,
    string Line,
    string Accent,
    string Muted,
    string Surface,
    string Border);

public sealed record MermaidSvg(string Source, double Width, double Height);

public sealed record MermaidImage(
    byte[] Png,
    int PixelWidth,
    int PixelHeight,
    double Width,
    double Height);

/// <summary>
/// Wraps Mermaider's pure .NET parser/layout/SVG renderer. Preview images use Svg.Skia
/// for rasterization; HTML export embeds the SVG itself. Everything stays local.
/// </summary>
public static partial class MermaidDiagramRenderer
{
    public const int MaxSourceLength = 50_000;
    public const float DefaultScale = 2f;
    private static readonly object RenderGate = new();

    public static bool TryRenderSvg(
        string? source,
        MermaidPalette palette,
        out MermaidSvg? diagram,
        out string? error)
    {
        diagram = null;
        error = null;
        var text = source?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            error = "The Mermaid diagram is empty.";
            return false;
        }

        if (text.Length > MaxSourceLength)
        {
            error = "The Mermaid diagram is too long to render.";
            return false;
        }

        try
        {
            string svg;
            lock (RenderGate)
            {
                svg = MermaidRenderer.RenderSvg(text, new RenderOptions
                {
                    Bg = palette.Background,
                    Fg = palette.Foreground,
                    Line = palette.Line,
                    Accent = palette.Accent,
                    Muted = palette.Muted,
                    Surface = palette.Surface,
                    Border = palette.Border,
                    ResolveColors = true
                });
            }

            var viewBox = ViewBoxRegex().Match(svg);
            if (!viewBox.Success ||
                !double.TryParse(viewBox.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var width) ||
                !double.TryParse(viewBox.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var height) ||
                width <= 0 || height <= 0)
            {
                error = "The Mermaid renderer returned an invalid SVG.";
                return false;
            }

            diagram = new MermaidSvg(svg, width, height);
            return true;
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    public static bool TryRenderPng(
        string? source,
        MermaidPalette palette,
        out MermaidImage? image,
        out string? error) =>
        TryRenderPng(source, palette, DefaultScale, out image, out error);

    public static bool TryRenderPng(
        string? source,
        MermaidPalette palette,
        float scale,
        out MermaidImage? image,
        out string? error)
    {
        image = null;
        if (!TryRenderSvg(source, palette, out var diagram, out error) || diagram is null)
        {
            return false;
        }

        try
        {
            scale = Math.Clamp(scale, 1f, 4f);
            lock (RenderGate)
            {
                using var svg = SKSvg.CreateFromSvg(diagram.Source);
                if (svg.Picture is null)
                {
                    error = "The Mermaid diagram could not be rasterized.";
                    return false;
                }

                using var stream = new MemoryStream();
                var saved = svg.Save(
                    stream,
                    SKColors.Transparent,
                    SKEncodedImageFormat.Png,
                    100,
                    scale,
                    scale);
                if (!saved || stream.Length == 0)
                {
                    error = "The Mermaid diagram could not be rasterized.";
                    return false;
                }

                image = new MermaidImage(
                    stream.ToArray(),
                    (int)Math.Ceiling(diagram.Width * scale),
                    (int)Math.Ceiling(diagram.Height * scale),
                    diagram.Width,
                    diagram.Height);
                return true;
            }
        }
        catch (Exception exception)
        {
            error = exception.Message;
            return false;
        }
    }

    [GeneratedRegex("viewBox=\"0 0 ([0-9.eE+-]+) ([0-9.eE+-]+)\"")]
    private static partial Regex ViewBoxRegex();
}
