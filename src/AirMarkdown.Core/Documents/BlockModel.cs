using System.Globalization;
using System.Text;

namespace AirMarkdown.Core.Documents;

/// <summary>What a block looks like in the preview and in exported HTML.</summary>
public enum BlockKind
{
    Paragraph,
    Heading,
    CodeBlock,
    ListItem,
    Table,
    ThematicBreak,
    HtmlBlock,
    Image,
    FrontMatter,
    FootnoteDefinition,
    DefinitionTerm,
    DefinitionItem,
    MathBlock,
    MermaidBlock
}

/// <summary>GitHub style alert kinds, rendered as a tinted quote.</summary>
public enum AlertKind
{
    None,
    Note,
    Tip,
    Important,
    Warning,
    Caution
}

/// <summary>Inline run kinds. Styles are already flattened onto each run.</summary>
public enum InlineKind
{
    Text,
    Code,
    Link,
    Image,
    Html,
    LineBreak,
    TaskCheckbox,
    FootnoteRef,
    Math
}

/// <summary>
/// One run of inline content. Emphasis is flattened into flags so renderers do not have
/// to walk a Markdig tree; a bold link is one run with <see cref="Bold"/> and
/// <see cref="Url"/> set.
/// </summary>
public sealed record InlineRun
{
    public required InlineKind Kind { get; init; }

    public string Text { get; init; } = string.Empty;

    public bool Bold { get; init; }

    public bool Italic { get; init; }

    public bool Strikethrough { get; init; }

    public bool Superscript { get; init; }

    public bool Subscript { get; init; }

    /// <summary>==marked== renders with a highlight background.</summary>
    public bool Marked { get; init; }

    /// <summary>++inserted++ renders underlined.</summary>
    public bool Inserted { get; init; }

    /// <summary>True when the run came from an inline &lt;u&gt; tag.</summary>
    public bool Underline { get; init; }

    /// <summary>True when the run came from an inline &lt;kbd&gt; tag.</summary>
    public bool Keyboard { get; init; }

    /// <summary>True when the run is an abbreviation expansion (rendered as &lt;abbr&gt;).</summary>
    public bool Abbreviation { get; init; }

    public bool HardBreak { get; init; }

    /// <summary>True for a <c>$$...$$</c> formula that uses display-style typesetting.</summary>
    public bool DisplayMath { get; init; }

    public bool Checked { get; init; }

    /// <summary>Link target for text runs; the click target for an image wrapped in a link.</summary>
    public string? Url { get; init; }

    /// <summary>When an image is wrapped in a link: the URL the click opens.</summary>
    public string? LinkUrl { get; init; }

    public string? Title { get; init; }

    /// <summary>Pixel width from a <c>{width=...}</c> attribute; zero when unset.</summary>
    public int ImageWidth { get; init; }

    /// <summary>Percent width from a <c>{width=50%}</c> attribute; zero when unset.</summary>
    public int ImageWidthPercent { get; init; }

    public int ImageHeight { get; init; }

    public TableColumnAlignment ImageAlignment { get; init; }

    public static InlineRun Plain(string text) => new() { Kind = InlineKind.Text, Text = text };
}

public enum TableColumnAlignment
{
    None,
    Left,
    Center,
    Right
}

public sealed record TableCellModel(
    string Text,
    IReadOnlyList<InlineRun> Inlines,
    TableColumnAlignment Alignment);

public sealed record TableRowModel(IReadOnlyList<TableCellModel> Cells, bool IsHeader);

/// <summary>
/// A block ready for rendering. It carries no Markdig types: this is the only shape the
/// view layer sees. <see cref="Start"/>/<see cref="Length"/> map the block back to the
/// editor source; <see cref="Hash"/> identifies its content for block diffing.
/// </summary>
public sealed record MarkdownBlock
{
    public required BlockKind Kind { get; init; }

    /// <summary>Zero-based source offset of the block.</summary>
    public int Start { get; init; }

    /// <summary>Source length; zero for synthetic blocks.</summary>
    public int Length { get; init; }

    /// <summary>Content hash, stable while the block text is unchanged.</summary>
    public string Hash { get; init; } = string.Empty;

    /// <summary>Heading level (1-6).</summary>
    public int Level { get; init; }

    public int QuoteDepth { get; init; }

    public int ListDepth { get; init; }

    /// <summary>List marker for the first paragraph of a list item ("3.", "•").</summary>
    public string? Marker { get; init; }

    public bool IsOrdered { get; init; }

    public bool IsLoose { get; init; }

    public bool IsTask { get; init; }

    public bool TaskChecked { get; init; }

    /// <summary>Fence info string, for example "csharp".</summary>
    public string? Info { get; init; }

    /// <summary>Raw text for code blocks and HTML blocks.</summary>
    public string Text { get; init; } = string.Empty;

    public IReadOnlyList<InlineRun> Inlines { get; init; } = [];

    public IReadOnlyList<TableRowModel> Rows { get; init; } = [];

    public string? ImageUrl { get; init; }

    public string? ImageAlt { get; init; }

    /// <summary>Image title, used as the visible caption; falls back to <see cref="ImageAlt"/>.</summary>
    public string? ImageTitle { get; init; }

    /// <summary>Plain text of a heading, used by the outline and the exported title.</summary>
    public string? HeadingText { get; init; }

    /// <summary>True when this block contained inline HTML that is shown as text.</summary>
    public bool HasInlineHtml { get; init; }

    /// <summary>Alert flavour for a GitHub style alert quote.</summary>
    public AlertKind Alert { get; init; }

    /// <summary>First block of one alert, so the label and border are drawn only once.</summary>
    public bool AlertStart { get; init; }

    /// <summary>Last block of one alert, so the tinted box closes with a bottom margin.</summary>
    public bool AlertEnd { get; init; }

    /// <summary>URL fragment of a heading, without the leading '#'.</summary>
    public string? Anchor { get; init; }

    /// <summary>Explicit id from a generic attribute <c>{#custom-id}</c>; wins over the slug.</summary>
    public string? CustomAnchor { get; init; }

    /// <summary>Classes from generic attributes <c>{.class}</c>.</summary>
    public IReadOnlyList<string> CssClasses { get; init; } = [];

    /// <summary>One-based footnote number; zero for everything else.</summary>
    public int FootnoteNumber { get; init; }

    /// <summary>First footnote definition, so the preview can draw one section header.</summary>
    public bool FootnoteStart { get; init; }

    /// <summary>Extra blocks belonging to the footnote above (lists, code, more paragraphs).</summary>
    public bool FootnoteContinuation { get; init; }

    /// <summary>Blocks nested inside the definition item above.</summary>
    public bool DefinitionContinuation { get; init; }

    /// <summary>Click target when a standalone image is wrapped in a link.</summary>
    public string? ImageLink { get; init; }

    /// <summary>Pixel width from a <c>{width=...}</c> attribute; zero when unset.</summary>
    public int ImageWidth { get; init; }

    /// <summary>Percent width from a <c>{width=50%}</c> attribute; zero when unset.</summary>
    public int ImageWidthPercent { get; init; }

    public int ImageHeight { get; init; }

    public TableColumnAlignment ImageAlignment { get; init; }

    public bool IsContainerStart => !string.IsNullOrEmpty(Marker) || QuoteDepth > 0 || ListDepth > 0;
}

public sealed record OutlineItem(int Level, string Text, int Start, int Length, string? Anchor);

/// <summary>
/// The immutable result of parsing one revision of the document. Rendering never asks
/// Markdig anything again.
/// </summary>
public sealed class BlockDocument
{
    public static BlockDocument Empty { get; } = new([], 0, 0);

    public BlockDocument(IReadOnlyList<MarkdownBlock> blocks, int sourceLength, double parseMilliseconds)
    {
        Blocks = blocks;
        SourceLength = sourceLength;
        ParseMilliseconds = parseMilliseconds;
        Outline = BuildOutline(blocks);
        HasInlineHtml = blocks.Any(static block => block.HasInlineHtml);
    }

    public IReadOnlyList<MarkdownBlock> Blocks { get; }

    public IReadOnlyList<OutlineItem> Outline { get; }

    public int SourceLength { get; }

    public double ParseMilliseconds { get; }

    public bool HasInlineHtml { get; }

    public int ReusedBlockCount(BlockDocument previous) => BlockDiff.Compute(previous, this).ReusedCount;

    private static OutlineItem[] BuildOutline(IReadOnlyList<MarkdownBlock> blocks)
    {
        var outline = new List<OutlineItem>();
        foreach (var block in blocks)
        {
            if (block.Kind == BlockKind.Heading && block.Level is >= 1 and <= 6)
            {
                outline.Add(new OutlineItem(block.Level, block.HeadingText ?? string.Empty, block.Start, block.Length, block.Anchor));
            }
        }

        return [.. outline];
    }
}

/// <summary>
/// A prefix/suffix diff over block content hashes. Editing one paragraph replaces one
/// block; blocks after it keep their view even though their source offsets moved.
/// </summary>
public sealed record BlockPatch(
    int PrefixCount,
    int RemovedCount,
    int AddedCount,
    IReadOnlyList<MarkdownBlock> NewBlocks)
{
    public static BlockPatch Empty { get; } = new(0, 0, 0, []);

    public bool IsEmpty => RemovedCount == 0 && AddedCount == 0;

    public int ReusedCount => NewBlocks.Count - AddedCount;
}

public static class BlockDiff
{
    /// <summary>
    /// Matches the common prefix and suffix by content hash. This is deliberately not an
    /// LCS: typing changes one block, and a prefix/suffix keeps that case at O(n) without
    /// allocating a table for a 1 MB document.
    /// </summary>
    public static BlockPatch Compute(BlockDocument oldDocument, BlockDocument newDocument) =>
        Compute(oldDocument.Blocks, newDocument.Blocks);

    public static BlockPatch Compute(
        IReadOnlyList<MarkdownBlock> oldBlocks,
        IReadOnlyList<MarkdownBlock> newBlocks)
    {
        var limit = Math.Min(oldBlocks.Count, newBlocks.Count);

        var prefix = 0;
        while (prefix < limit && HashEquals(oldBlocks[prefix], newBlocks[prefix]))
        {
            prefix++;
        }

        var suffix = 0;
        while (suffix < limit - prefix &&
               HashEquals(oldBlocks[oldBlocks.Count - 1 - suffix], newBlocks[newBlocks.Count - 1 - suffix]))
        {
            suffix++;
        }

        var removed = oldBlocks.Count - prefix - suffix;
        var added = newBlocks.Count - prefix - suffix;
        if (removed == 0 && added == 0)
        {
            return BlockPatch.Empty with { NewBlocks = newBlocks };
        }

        return new BlockPatch(prefix, removed, added, newBlocks);
    }

    private static bool HashEquals(MarkdownBlock left, MarkdownBlock right) =>
        left.Kind == right.Kind &&
        string.Equals(left.Hash, right.Hash, StringComparison.Ordinal);
}

/// <summary>
/// Word rules, written down once so the status bar, the README and the tests agree:
/// every CJK ideograph, kana or hangul syllable is one word; latin runs are split on
/// whitespace and punctuation.
/// </summary>
public readonly record struct DocumentStatistics(int Words, int Characters, int Lines)
{
    public static DocumentStatistics Compute(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return new DocumentStatistics(0, 0, 1);
        }

        var words = 0;
        var characters = 0;
        var lines = 1;
        var inLatinWord = false;
        var latinHasContent = false;

        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == '\r')
            {
                continue;
            }

            if (rune.Value == '\n')
            {
                lines++;
                FlushWord();
                continue;
            }

            characters++;

            if (IsCjkWord(rune))
            {
                FlushWord();
                words++;
                continue;
            }

            if (Rune.IsLetterOrDigit(rune) || rune.Value is '\'' or '\u2019' or '-')
            {
                inLatinWord = true;
                latinHasContent |= Rune.IsLetterOrDigit(rune);
                continue;
            }

            FlushWord();
        }

        FlushWord();
        return new DocumentStatistics(words, characters, lines);

        void FlushWord()
        {
            if (inLatinWord && latinHasContent)
            {
                words++;
            }

            inLatinWord = false;
            latinHasContent = false;
        }
    }

    private static bool IsCjkWord(Rune rune) => rune.Value switch
    {
        >= 0x3040 and <= 0x30FF => true,   // hiragana + katakana
        >= 0x3400 and <= 0x4DBF => true,   // CJK extension A
        >= 0x4E00 and <= 0x9FFF => true,   // CJK unified ideographs
        >= 0xAC00 and <= 0xD7AF => true,   // hangul syllables
        >= 0xF900 and <= 0xFAFF => true,   // CJK compatibility ideographs
        >= 0x20000 and <= 0x2FA1F => true, // CJK extensions B-F
        _ => false
    };
}

internal static class BlockText
{
    /// <summary>Flattens runs to plain text; used for headings, tables and exported titles.</summary>
    public static string ToPlainText(IReadOnlyList<InlineRun> runs)
    {
        if (runs.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var run in runs)
        {
            if (run.Kind == InlineKind.LineBreak)
            {
                builder.Append(' ');
            }
            else
            {
                builder.Append(run.Text);
            }
        }

        return builder.ToString().Trim();
    }

    public static string Canonical(IReadOnlyList<InlineRun> runs)
    {
        var builder = new StringBuilder();
        foreach (var run in runs)
        {
            builder.Append((int)run.Kind).Append('\u001f')
                .Append(run.Bold ? '1' : '0')
                .Append(run.Italic ? '1' : '0')
                .Append(run.Strikethrough ? '1' : '0')
                .Append(run.Superscript ? '1' : '0')
                .Append(run.Subscript ? '1' : '0')
                .Append(run.Marked ? '1' : '0')
                .Append(run.Inserted ? '1' : '0')
                .Append(run.Underline ? '1' : '0')
                .Append(run.Keyboard ? '1' : '0')
                .Append(run.Abbreviation ? '1' : '0')
                .Append(run.HardBreak ? '1' : '0')
                .Append(run.Checked ? '1' : '0')
                .Append(run.DisplayMath ? '1' : '0')
                .Append('\u001f')
                .Append(run.Url)
                .Append('\u001f')
                .Append(run.LinkUrl)
                .Append('\u001f')
                .Append(run.ImageWidth)
                .Append('x')
                .Append(run.ImageHeight)
                .Append('p')
                .Append(run.ImageWidthPercent)
                .Append((int)run.ImageAlignment)
                .Append('\u001f')
                .Append(run.Text)
                .Append('\u001e');
        }

        return builder.ToString();
    }
}
