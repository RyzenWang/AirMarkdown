using Avalonia;
using Avalonia.Media;
using AvaloniaEdit.Rendering;

namespace AirMarkdown.App.Editing;

/// <summary>
/// Quiet background band behind the current paragraph while focus writing is active.
/// Drawing happens below the text layer, so selection and syntax highlighting stay on top.
/// </summary>
public sealed class CurrentParagraphRenderer : IBackgroundRenderer
{
    public bool Enabled { get; set; }

    public int FirstLine { get; set; } = -1;

    public int LastLine { get; set; } = -1;

    public IBrush Background { get; set; } = Brushes.Transparent;

    public KnownLayer Layer => KnownLayer.Background;

    public void Draw(TextView textView, DrawingContext drawingContext)
    {
        if (!Enabled || FirstLine <= 0 || LastLine < FirstLine || !textView.VisualLinesValid)
        {
            return;
        }

        foreach (var line in textView.VisualLines)
        {
            if (line.LastDocumentLine.LineNumber < FirstLine)
            {
                continue;
            }

            if (line.FirstDocumentLine.LineNumber > LastLine)
            {
                break;
            }

            var width = Math.Max(0, textView.Bounds.Width);
            var top = line.VisualTop - textView.ScrollOffset.Y;
            var rect = new Rect(0, top, width, line.Height);
            drawingContext.FillRectangle(Background, rect);
        }
    }
}
