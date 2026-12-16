using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaShape = Avalonia.Controls.Shapes.Path;

namespace AirMarkdown.App.Services;

/// <summary>
/// A vector icon on a fixed 24 × 24 design canvas. Using a Viewbox instead of stretching each
/// Path to its own bounding box keeps icons the same optical size and centred in their button.
/// The Path stays vector at every DPI, so it is not rasterised or upscaled.
/// </summary>
public sealed class IconVisual : Viewbox
{
    public IconVisual(string geometryKey, double size, string brushKey = "Ink", double strokeThickness = 1.7)
    {
        Path = new AvaloniaShape
        {
            Data = ThemeResources.Geometry(geometryKey),
            StrokeThickness = strokeThickness,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        ThemeResources.SetDynamic(Path, AvaloniaShape.StrokeProperty, brushKey);

        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(Path);
        Child = canvas;
        Width = size;
        Height = size;
        Stretch = Stretch.Uniform;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
    }

    public AvaloniaShape Path { get; }
}
