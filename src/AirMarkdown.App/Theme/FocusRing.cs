using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Theme;

/// <summary>A 2 px coral focus ring, offset from the control edge.</summary>
public sealed class FocusRing : Control
{
    public override void Render(DrawingContext context)
    {
        var brush = ThemeResources.Brush("Coral", Color.Parse("#E3563B"));
        var pen = new Pen(brush, 2);
        var inset = 3.0;
        var width = Math.Max(0, Bounds.Width - inset * 2);
        var height = Math.Max(0, Bounds.Height - inset * 2);
        if (width <= 0 || height <= 0)
        {
            return;
        }

        context.DrawRectangle(null, pen, new Rect(inset, inset, width, height), 7, 7);
    }
}
