using System.Globalization;
using Avalonia.Media;
using AirMarkdown.Core.Rendering;

namespace AirMarkdown.App.Preview;

internal sealed record PreviewGraphic(
    byte[]? Png,
    double Width,
    double Height,
    double Descent,
    string? Error)
{
    public bool IsReady => Png is { Length: > 0 } && string.IsNullOrEmpty(Error);
}

/// <summary>
/// Renders and caches the PNG assets consumed by the Avalonia preview. The cache stores only
/// encoded bytes; each visible control owns and disposes its own decoded bitmap.
/// </summary>
internal static class PreviewGraphics
{
    private const int MaxEntries = 128;
    private const float InlineMathSize = 16f;
    private const float BlockMathSize = 22f;
    private static readonly object Gate = new();
    private static readonly Dictionary<string, CacheEntry> Cache = new(StringComparer.Ordinal);
    private static long _clock;

    public static PreviewGraphic Math(string source, bool displayMath, PreviewPalette palette)
    {
        var color = ToHex(palette.Ink);
        var fontSize = displayMath ? BlockMathSize : InlineMathSize;
        var key = string.Join(
            '\u001f',
            "math",
            color,
            fontSize.ToString("R", CultureInfo.InvariantCulture),
            displayMath ? "1" : "0",
            source);
        return GetOrAdd(key, () =>
        {
            if (!MathRenderer.TryRender(
                    source,
                    fontSize,
                    displayMath,
                    color,
                    MathRenderer.DefaultScale,
                    out var image,
                    out var error) ||
                image is null)
            {
                return new PreviewGraphic(null, 0, 0, 0, CleanError(error));
            }

            return new PreviewGraphic(image.Png, image.Width, image.Height, image.Descent, null);
        });
    }

    public static PreviewGraphic Mermaid(string source, PreviewPalette palette)
    {
        var colors = MermaidPaletteFor(palette);
        var key = string.Join(
            '\u001f',
            "mermaid",
            colors.Background,
            colors.Foreground,
            colors.Line,
            colors.Accent,
            colors.Muted,
            colors.Surface,
            colors.Border,
            source);
        return GetOrAdd(key, () =>
        {
            if (!MermaidDiagramRenderer.TryRenderPng(
                    source,
                    colors,
                    MermaidDiagramRenderer.DefaultScale,
                    out var image,
                    out var error) ||
                image is null)
            {
                return new PreviewGraphic(null, 0, 0, 0, CleanError(error));
            }

            return new PreviewGraphic(image.Png, image.Width, image.Height, 0, null);
        });
    }

    public static MermaidPalette MermaidPaletteFor(PreviewPalette palette) => new(
        ToHex(palette.Surface),
        ToHex(palette.Ink),
        ToHex(palette.InkSecondary),
        ToHex(palette.Coral),
        ToHex(palette.InkTertiary),
        ToHex(palette.SurfaceAlt),
        ToHex(palette.Border));

    public static string ToHex(IBrush brush) =>
        brush is ISolidColorBrush { Color: var color }
            ? string.Create(CultureInfo.InvariantCulture, $"#{color.R:X2}{color.G:X2}{color.B:X2}")
            : "#000000";

    internal static void ClearForTest()
    {
        lock (Gate)
        {
            Cache.Clear();
            _clock = 0;
        }
    }

    internal static int CountForTest
    {
        get
        {
            lock (Gate)
            {
                return Cache.Count;
            }
        }
    }

    private static PreviewGraphic GetOrAdd(string key, Func<PreviewGraphic> create)
    {
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var cached))
            {
                cached.LastUsed = ++_clock;
                return cached.Value;
            }
        }

        // Rendering can take a few milliseconds for a large diagram. Do it outside the cache
        // lock so another visible item can proceed, then publish the first result.
        var created = create();
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var existing))
            {
                existing.LastUsed = ++_clock;
                return existing.Value;
            }

            Cache[key] = new CacheEntry(created, ++_clock);
            if (Cache.Count > MaxEntries)
            {
                var oldestKey = Cache.MinBy(pair => pair.Value.LastUsed).Key;
                if (oldestKey is not null)
                {
                    Cache.Remove(oldestKey);
                }
            }

            return created;
        }
    }

    private static string CleanError(string? error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            return "Render failed.";
        }

        var text = error.Trim();
        return text.Length <= 400 ? text : text[..400] + "…";
    }

    private sealed class CacheEntry(PreviewGraphic value, long lastUsed)
    {
        public PreviewGraphic Value { get; } = value;
        public long LastUsed { get; set; } = lastUsed;
    }
}
