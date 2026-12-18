using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private SelectableTextBlock? _previewPressBlock;
    private int _previewPressOffset;
    private bool _previewCrossSelecting;

    /// <summary>
    /// Tests can select a range across preview blocks without synthesising pointer hit tests.
    /// The pointer path uses the same <see cref="ApplyPreviewCrossSelection"/> implementation.
    /// </summary>
    internal IReadOnlyList<SelectableTextBlock> PreviewSelectableBlocksForTest =>
        EnumeratePreviewTextBlocks();

    internal void SelectPreviewRangeForTest(
        SelectableTextBlock anchor,
        int anchorOffset,
        SelectableTextBlock focus,
        int focusOffset)
    {
        _previewCrossSelecting = true;
        ApplyPreviewCrossSelection(anchor, anchorOffset, focus, focusOffset);
    }

    internal string PreviewSelectedTextForTest => BuildPreviewSelectedText();

    internal static string PreviewTextForTest(SelectableTextBlock block) => PreviewTextOf(block);

    private void BeginPreviewSelection(PointerPressedEventArgs e)
    {
        ResetPreviewSelection();
        var point = e.GetPosition(_previewList);
        var block = FindPreviewTextBlockAtPoint(point);
        if (block is null)
        {
            return;
        }

        _previewPressBlock = block;
        _previewPressOffset = GetPreviewTextOffset(block, point);
    }

    private void EndPreviewSelection(PointerReleasedEventArgs e)
    {
        if (_previewCrossSelecting)
        {
            e.Handled = true;
        }

        _previewPressBlock = null;
        _previewPressOffset = 0;
    }

    private void OnPreviewPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_previewPointerDown || _previewPressBlock is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(_previewList).Properties.IsLeftButtonPressed)
        {
            return;
        }

        var point = e.GetPosition(_previewList);
        var block = FindPreviewTextBlockAtPoint(point);
        if (block is null)
        {
            return;
        }

        if (!_previewCrossSelecting && ReferenceEquals(block, _previewPressBlock))
        {
            // Inside one block the built-in SelectableTextBlock selection remains in charge.
            return;
        }

        _previewCrossSelecting = true;
        ApplyPreviewCrossSelection(
            _previewPressBlock,
            _previewPressOffset,
            block,
            GetPreviewTextOffset(block, point));
        e.Handled = true;
    }

    private async void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (!_previewCrossSelecting || e.Key != Key.C)
        {
            return;
        }

        if (!e.KeyModifiers.HasFlag(KeyModifiers.Control) &&
            !e.KeyModifiers.HasFlag(KeyModifiers.Meta))
        {
            return;
        }

        var text = BuildPreviewSelectedText();
        if (text.Length == 0)
        {
            return;
        }

        e.Handled = true;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(text);
            }
        }
        catch
        {
            // Clipboard access is best effort.
        }
    }

    private SelectableTextBlock? FindPreviewTextBlockAtPoint(Point pointInPreview)
    {
        var visual = _previewList.GetVisualAt(pointInPreview);
        return visual?
            .GetSelfAndVisualAncestors()
            .OfType<SelectableTextBlock>()
            .FirstOrDefault(block => block.IsEffectivelyVisible);
    }

    private List<SelectableTextBlock> EnumeratePreviewTextBlocks()
    {
        if (_previewList is null)
        {
            return [];
        }

        return _previewList
            .GetVisualDescendants()
            .OfType<SelectableTextBlock>()
            .Where(block => block.IsEffectivelyVisible && block.Bounds.Width > 0 && block.Bounds.Height > 0)
            .OrderBy(block => block.TranslatePoint(new Point(0, 0), _previewList)?.Y ?? 0)
            .ThenBy(block => block.TranslatePoint(new Point(0, 0), _previewList)?.X ?? 0)
            .ToList();
    }

    private int GetPreviewTextOffset(SelectableTextBlock block, Point pointInPreview)
    {
        var origin = block.TranslatePoint(new Point(0, 0), _previewList);
        var local = origin is null ? new Point(0, 0) : pointInPreview - origin.Value;
        var layout = block.TextLayout;
        if (layout is null)
        {
            return 0;
        }

        var hitPoint = new Point(
            Math.Max(0, local.X - block.Padding.Left),
            Math.Max(0, local.Y - block.Padding.Top));
        var hit = layout.HitTestPoint(hitPoint);
        return Math.Clamp(hit.TextPosition, 0, PreviewTextOf(block).Length);
    }

    private void ApplyPreviewCrossSelection(
        SelectableTextBlock anchor,
        int anchorOffset,
        SelectableTextBlock focus,
        int focusOffset)
    {
        var blocks = EnumeratePreviewTextBlocks();
        var anchorIndex = blocks.IndexOf(anchor);
        var focusIndex = blocks.IndexOf(focus);
        if (anchorIndex < 0 || focusIndex < 0)
        {
            return;
        }

        var startIndex = anchorIndex;
        var startOffset = anchorOffset;
        var endIndex = focusIndex;
        var endOffset = focusOffset;
        if (startIndex > endIndex || (startIndex == endIndex && startOffset > endOffset))
        {
            (startIndex, endIndex) = (endIndex, startIndex);
            (startOffset, endOffset) = (endOffset, startOffset);
        }

        ClearPreviewSelections(blocks);
        for (var i = startIndex; i <= endIndex; i++)
        {
            var length = PreviewTextOf(blocks[i]).Length;
            var start = i == startIndex ? Math.Clamp(startOffset, 0, length) : 0;
            var end = i == endIndex ? Math.Clamp(endOffset, 0, length) : length;
            if (start > end)
            {
                (start, end) = (end, start);
            }

            if (start == end)
            {
                continue;
            }

            blocks[i].SelectionStart = start;
            blocks[i].SelectionEnd = end;
        }
    }

    private string BuildPreviewSelectedText()
    {
        var builder = new StringBuilder();
        var first = true;
        foreach (var block in EnumeratePreviewTextBlocks())
        {
            var start = Math.Min(block.SelectionStart, block.SelectionEnd);
            var end = Math.Max(block.SelectionStart, block.SelectionEnd);
            if (end <= start)
            {
                continue;
            }

            var text = PreviewTextOf(block);
            start = Math.Clamp(start, 0, text.Length);
            end = Math.Clamp(end, 0, text.Length);
            if (end <= start)
            {
                continue;
            }

            if (!first)
            {
                builder.Append('\n');
            }

            builder.Append(text, start, end - start);
            first = false;
        }

        return builder.ToString();
    }

    private void ResetPreviewSelection()
    {
        _previewCrossSelecting = false;
        _previewPressBlock = null;
        _previewPressOffset = 0;
        if (_previewList is null)
        {
            return;
        }

        foreach (var block in _previewList.GetVisualDescendants().OfType<SelectableTextBlock>())
        {
            block.ClearSelection();
        }
    }

    private static void ClearPreviewSelections(IEnumerable<SelectableTextBlock> blocks)
    {
        foreach (var block in blocks)
        {
            block.ClearSelection();
        }
    }

    private static string PreviewTextOf(SelectableTextBlock block)
    {
        if (block.Inlines is not { Count: > 0 } inlines)
        {
            return block.Text ?? string.Empty;
        }

        var builder = new StringBuilder();
        AppendInlineText(inlines, builder);
        return builder.ToString();
    }

    private static void AppendInlineText(InlineCollection inlines, StringBuilder builder)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case Run run:
                    builder.Append(run.Text);
                    break;
                case LineBreak:
                    builder.Append('\n');
                    break;
                case Span span:
                    AppendInlineText(span.Inlines, builder);
                    break;
            }
        }
    }
}
