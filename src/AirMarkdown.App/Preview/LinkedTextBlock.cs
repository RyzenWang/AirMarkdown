using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;

namespace AirMarkdown.App.Preview;

/// <summary>
/// Selectable text with links. Avalonia 12 no longer ships a Hyperlink inline, so link
/// ranges are recorded while building the inline collection and hit-tested on click.
/// Inline images are embedded as <see cref="InlineUIContainer"/> children.
/// </summary>
public sealed class LinkedTextBlock : SelectableTextBlock
{
    private static readonly Cursor HandCursor = new(StandardCursorType.Hand);
    private readonly List<LinkRange> _links = [];
    private readonly Action<string> _onLink;
    private readonly Func<InlineRun, Control?>? _inlineImage;
    private Point _pressedPoint;
    private int _textOffset;
    private string? _tooltip;

    public LinkedTextBlock(
        PreviewPalette palette,
        IReadOnlyList<InlineRun> runs,
        Action<string> onLink,
        Func<InlineRun, Control?>? inlineImage = null)
    {
        _onLink = onLink;
        _inlineImage = inlineImage;
        TextWrapping = TextWrapping.Wrap;
        Build(palette, runs);

        PointerMoved += OnPointerMoved;
        // SelectableTextBlock marks pointer events handled while it manages selection, so
        // these two must run even for handled events or a left-click never reaches the link.
        AddHandler(PointerPressedEvent, OnPointerPressed, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(PointerReleasedEvent, OnPointerReleased, RoutingStrategies.Bubble, handledEventsToo: true);
        PointerExited += OnPointerExited;
    }

    private void Build(PreviewPalette palette, IReadOnlyList<InlineRun> runs)
    {
        foreach (var run in runs)
        {
            if (run.Kind == InlineKind.LineBreak)
            {
                Inlines!.Add(new LineBreak());
                _textOffset++;
                continue;
            }

            // A <br> inside text (common in table cells) is a line break rather than source.
            if (run.Kind == InlineKind.Html && IsLineBreakTag(run.Text))
            {
                Inlines!.Add(new LineBreak());
                _textOffset++;
                continue;
            }

            if ((run.Kind is InlineKind.Image or InlineKind.Math) && _inlineImage is not null)
            {
                var control = _inlineImage(run);
                if (control is not null)
                {
                    // The image occupies layout space but no text, so the character offsets
                    // used for hit testing stay aligned with the text around it.
                    Inlines!.Add(new InlineUIContainer { Child = control });
                    continue;
                }
            }

            var text = run.Kind switch
            {
                InlineKind.TaskCheckbox => run.Checked ? "☑ " : "☐ ",
                InlineKind.Image => string.IsNullOrWhiteSpace(run.Text) ? "▧" : "▧ " + run.Text,
                InlineKind.FootnoteRef => "[" + run.Text + "]",
                InlineKind.Html => run.Text,
                InlineKind.Math => run.DisplayMath ? "$$" + run.Text + "$$" : "$" + run.Text + "$",
                _ => run.Text
            };

            if (text.Length == 0)
            {
                continue;
            }

            var linkUrl = run.Kind == InlineKind.Image ? run.LinkUrl : run.Url;
            var hasLink = !string.IsNullOrWhiteSpace(linkUrl);
            var lineStart = _textOffset;
            if (hasLink &&
                run.Kind is InlineKind.Text or InlineKind.Link or InlineKind.FootnoteRef or InlineKind.Image or InlineKind.Math)
            {
                _links.Add(new LinkRange(lineStart, text.Length, linkUrl!, run.Title));
            }

            var inline = new Run(text)
            {
                FontWeight = run.Bold ? FontWeight.SemiBold : FontWeight.Normal,
                FontStyle = run.Italic ? FontStyle.Italic : FontStyle.Normal
            };

            if (run.Superscript)
            {
                inline.FontSize = 11;
                inline.BaselineAlignment = BaselineAlignment.Top;
            }
            else if (run.Subscript)
            {
                inline.FontSize = 11;
                inline.BaselineAlignment = BaselineAlignment.Bottom;
            }

            if (run.Marked)
            {
                inline.Background = HighlightBrush(palette);
            }

            if (run.Inserted)
            {
                inline.Foreground = palette.Teal;
            }

            if (run.Kind == InlineKind.FootnoteRef)
            {
                inline.FontSize = 11;
                inline.Foreground = palette.Coral;
            }
            else if (run.Kind == InlineKind.Code)
            {
                inline.FontFamily = palette.MonoFont;
                inline.FontSize = 13;
                inline.Foreground = palette.Teal;
                inline.Background = palette.SurfaceAlt;
            }
            else if (run.Kind == InlineKind.Html)
            {
                inline.Foreground = palette.InkTertiary;
            }
            else if (hasLink && run.Kind != InlineKind.Image)
            {
                inline.Foreground = palette.Coral;
            }

            if (run.Keyboard)
            {
                inline.FontFamily = palette.MonoFont;
                inline.FontSize = 12;
                inline.Foreground = palette.InkSecondary;
                inline.Background = palette.SurfaceAlt;
            }

            var decorations = new TextDecorationCollection();
            if (hasLink || run.Inserted || run.Underline)
            {
                decorations.Add(Avalonia.Media.TextDecorations.Underline[0]);
            }

            if (run.Strikethrough)
            {
                decorations.Add(Avalonia.Media.TextDecorations.Strikethrough[0]);
            }

            if (decorations.Count > 0)
            {
                inline.TextDecorations = decorations;
            }

            Inlines!.Add(inline);
            _textOffset += text.Length;
        }
    }

    private static bool IsLineBreakTag(string tag) =>
        tag.Trim().ToLowerInvariant() is "<br>" or "<br/>" or "<br />";

    private static IBrush HighlightBrush(PreviewPalette palette) =>
        palette.Caution is ISolidColorBrush solid
            ? new SolidColorBrush(solid.Color) { Opacity = 0.26 }
            : palette.Caution;

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        var point = e.GetPosition(this);
        var link = HitTestLink(point);
        Cursor = link is null ? Cursor.Default : HandCursor;

        var title = link?.Title;
        if (string.Equals(title, _tooltip, StringComparison.Ordinal))
        {
            return;
        }

        _tooltip = title;
        if (string.IsNullOrEmpty(title))
        {
            HoverTip.HideIf(this);
        }
        else
        {
            HoverTip.ShowAt(this, title, new Point(point.X + 12, point.Y + 18));
        }
    }

    private void OnPointerExited(object? sender, PointerEventArgs e)
    {
        _tooltip = null;
        HoverTip.HideIf(this);
    }

    private void OnPointerPressed(object? sender, PointerPressedEventArgs e) =>
        _pressedPoint = e.GetPosition(this);

    private void OnPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        var point = e.GetPosition(this);
        if (Math.Abs(point.X - _pressedPoint.X) + Math.Abs(point.Y - _pressedPoint.Y) > 4)
        {
            return;
        }

        if (SelectionStart != SelectionEnd)
        {
            return;
        }

        var link = HitTestLink(point);
        if (link is not null)
        {
            _onLink(link.Value.Url);
        }
    }

    private LinkRange? HitTestLink(Point point)
    {
        var layout = TextLayout;
        if (layout is null || _links.Count == 0)
        {
            return null;
        }

        var hit = layout.HitTestPoint(in point);
        var position = hit.TextPosition;
        foreach (var link in _links)
        {
            if (position >= link.Start && position < link.Start + link.Length)
            {
                return link;
            }
        }

        return null;
    }

    private readonly record struct LinkRange(int Start, int Length, string Url, string? Title);
}
