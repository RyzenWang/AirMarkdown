using System.Diagnostics;
using System.Text;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace AirMarkdown.Core.Documents;

/// <summary>
/// Turns Markdown source into the flat block list the preview renders. Markdig types are
/// consumed here and never leave this class.
/// </summary>
public sealed class MarkdownParser
{
    private readonly MarkdownPipeline _pipeline;

    public MarkdownParser()
    {
        _pipeline = new MarkdownPipelineBuilder()
            .UsePreciseSourceLocation()
            .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
            .UsePipeTables()
            .UseTaskLists()
            .UseAutoLinks()
            .Build();
    }

    public BlockDocument Parse(string text, CancellationToken cancellationToken = default)
    {
        text ??= string.Empty;
        var stopwatch = Stopwatch.StartNew();
        var document = Markdown.Parse(text, _pipeline);
        var blocks = new List<MarkdownBlock>(document.Count);
        var context = new FlattenContext(blocks);

        for (var i = 0; i < document.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Visit(document[i], quoteDepth: 0, list: null, context);
        }

        stopwatch.Stop();
        return new BlockDocument(blocks, text.Length, stopwatch.Elapsed.TotalMilliseconds);
    }

    private static void Visit(Block block, int quoteDepth, ListContext? list, FlattenContext context)
    {
        switch (block)
        {
            case HeadingBlock heading:
                AddHeading(heading, quoteDepth, list, context);
                break;

            case ParagraphBlock paragraph:
                AddParagraph(
                    paragraph,
                    quoteDepth,
                    list,
                    list?.Marker,
                    context);
                break;

            case QuoteBlock quote:
                foreach (var child in quote)
                {
                    Visit(child, quoteDepth + 1, list, context);
                }

                break;

            case ListBlock listBlock:
                AddList(listBlock, quoteDepth, list, context);
                break;

            case FencedCodeBlock fenced:
                AddCode(fenced, quoteDepth, list, fenced.Info, context);
                break;

            case CodeBlock code:
                AddCode(code, quoteDepth, list, info: null, context);
                break;

            case ThematicBreakBlock:
                Add(new MarkdownBlock
                {
                    Kind = BlockKind.ThematicBreak,
                    Start = SpanStart(block),
                    Length = SpanLength(block),
                    QuoteDepth = quoteDepth,
                    ListDepth = list?.Depth ?? 0
                });
                break;

            case HtmlBlock html:
                Add(new MarkdownBlock
                {
                    Kind = BlockKind.HtmlBlock,
                    Start = SpanStart(block),
                    Length = SpanLength(block),
                    QuoteDepth = quoteDepth,
                    ListDepth = list?.Depth ?? 0,
                    Text = TrimTrailingNewline(html.Lines.ToString())
                });
                break;

            case Table table:
                AddTable(table, quoteDepth, list, context);
                break;

            case ContainerBlock container:
                foreach (var child in container)
                {
                    Visit(child, quoteDepth, list, context);
                }

                break;
        }

        return;

        void Add(MarkdownBlock value)
        {
            var hash = ComputeHash(value);
            context.Blocks.Add(value with { Hash = hash });
        }
    }

    private static void AddHeading(HeadingBlock heading, int quoteDepth, ListContext? list, FlattenContext context)
    {
        var runs = FlattenInlines(heading.Inline);
        var block = new MarkdownBlock
        {
            Kind = BlockKind.Heading,
            Start = SpanStart(heading),
            Length = SpanLength(heading),
            Level = Math.Clamp(heading.Level, 1, 6),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Inlines = runs,
            HeadingText = BlockText.ToPlainText(runs),
            HasInlineHtml = runs.Any(static run => run.Kind == InlineKind.Html)
        };
        context.Blocks.Add(block with { Hash = ComputeHash(block) });
    }

    private static void AddParagraph(
        ParagraphBlock paragraph,
        int quoteDepth,
        ListContext? list,
        string? marker,
        FlattenContext context)
    {
        var runs = FlattenInlines(paragraph.Inline);

        var task = TakeTaskState(runs);
        var significant = runs.Where(static run =>
            run.Kind != InlineKind.Text || !string.IsNullOrWhiteSpace(run.Text)).ToArray();

        // A paragraph that contains exactly one image is an image block: it can be laid
        // out at text width instead of being squeezed into the inline flow.
        if (!task.IsTask && significant.Length == 1 && significant[0].Kind == InlineKind.Image)
        {
            var image = significant[0];
            var imageBlock = new MarkdownBlock
            {
                Kind = BlockKind.Image,
                Start = SpanStart(paragraph),
                Length = SpanLength(paragraph),
                QuoteDepth = quoteDepth,
                ListDepth = list?.Depth ?? 0,
                Marker = marker,
                IsOrdered = list?.IsOrdered ?? false,
                IsLoose = list?.IsLoose ?? false,
                ImageUrl = image.Url,
                ImageAlt = image.Text,
                Inlines = [image]
            };
            context.Blocks.Add(imageBlock with { Hash = ComputeHash(imageBlock) });
            return;
        }

        var kind = list is null ? BlockKind.Paragraph : BlockKind.ListItem;
        var block = new MarkdownBlock
        {
            Kind = kind,
            Start = SpanStart(paragraph),
            Length = SpanLength(paragraph),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Marker = marker,
            IsOrdered = list?.IsOrdered ?? false,
            IsLoose = list?.IsLoose ?? false,
            IsTask = task.IsTask,
            TaskChecked = task.Checked,
            Inlines = runs,
            HasInlineHtml = runs.Any(static run => run.Kind == InlineKind.Html)
        };
        context.Blocks.Add(block with { Hash = ComputeHash(block) });
    }

    private static void AddList(ListBlock listBlock, int quoteDepth, ListContext? parent, FlattenContext context)
    {
        var depth = (parent?.Depth ?? 0) + 1;
        var orderedStart = 1;
        if (listBlock.IsOrdered &&
            !string.IsNullOrWhiteSpace(listBlock.OrderedStart) &&
            int.TryParse(listBlock.OrderedStart, out var parsedStart))
        {
            orderedStart = parsedStart;
        }

        for (var itemIndex = 0; itemIndex < listBlock.Count; itemIndex++)
        {
            var item = (ListItemBlock)listBlock[itemIndex];
            var marker = listBlock.IsOrdered
                ? (orderedStart + itemIndex).ToString(System.Globalization.CultureInfo.InvariantCulture) + listBlock.OrderedDelimiter
                : "•";

            var itemContext = new ListContext(depth, marker, listBlock.IsOrdered, listBlock.IsLoose);
            var firstParagraph = true;

            foreach (var child in item)
            {
                switch (child)
                {
                    case ParagraphBlock paragraph:
                        AddParagraph(
                            paragraph,
                            quoteDepth,
                            itemContext,
                            firstParagraph ? marker : null,
                            context);
                        firstParagraph = false;
                        break;

                    case ListBlock nested:
                        AddList(nested, quoteDepth, itemContext, context);
                        break;

                    case ContainerBlock container:
                        foreach (var nestedChild in container)
                        {
                            Visit(nestedChild, quoteDepth, itemContext with { Marker = null }, context);
                        }

                        break;

                    default:
                        Visit(child, quoteDepth, itemContext with { Marker = null }, context);
                        break;
                }
            }
        }
    }

    private static void AddCode(
        CodeBlock block,
        int quoteDepth,
        ListContext? list,
        string? info,
        FlattenContext context)
    {
        var language = NormalizeInfo(info);
        var text = TrimTrailingNewline(block.Lines.ToString());
        var value = new MarkdownBlock
        {
            Kind = BlockKind.CodeBlock,
            Start = SpanStart(block),
            Length = SpanLength(block),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Marker = null,
            Info = language,
            Text = text
        };
        context.Blocks.Add(value with { Hash = ComputeHash(value) });
    }

    private static void AddTable(Table table, int quoteDepth, ListContext? list, FlattenContext context)
    {
        var columnCount = table.ColumnDefinitions.Count;
        if (columnCount == 0)
        {
            foreach (var row in table.OfType<TableRow>())
            {
                foreach (var cell in row.OfType<TableCell>())
                {
                    columnCount = Math.Max(columnCount, cell.ColumnIndex + 1);
                }
            }
        }

        var alignments = new TableColumnAlignment[columnCount];
        for (var i = 0; i < columnCount && i < table.ColumnDefinitions.Count; i++)
        {
            alignments[i] = table.ColumnDefinitions[i].Alignment switch
            {
                TableColumnAlign.Left => TableColumnAlignment.Left,
                TableColumnAlign.Center => TableColumnAlignment.Center,
                TableColumnAlign.Right => TableColumnAlignment.Right,
                _ => TableColumnAlignment.None
            };
        }

        var rows = new List<TableRowModel>(table.Count);
        var rowIndex = 0;
        foreach (var row in table.OfType<TableRow>())
        {
            var cells = new List<TableCellModel>(columnCount);
            for (var i = 0; i < columnCount; i++)
            {
                cells.Add(new TableCellModel(string.Empty, [], alignments[i]));
            }

            var occupied = 0;
            foreach (var cell in row.OfType<TableCell>())
            {
                if (occupied < 0 || occupied >= cells.Count)
                {
                    break;
                }

                var runs = new List<InlineRun>();
                foreach (var child in cell)
                {
                    if (child is ParagraphBlock paragraph)
                    {
                        if (runs.Count > 0)
                        {
                            runs.Add(InlineRun.Plain(" "));
                        }

                        runs.AddRange(FlattenInlines(paragraph.Inline));
                    }
                    else if (child is CodeBlock code)
                    {
                        runs.Add(new InlineRun { Kind = InlineKind.Code, Text = code.Lines.ToString() });
                    }
                }

                cells[occupied] = new TableCellModel(
                    BlockText.ToPlainText(runs),
                    runs,
                    alignments[occupied]);
                occupied += Math.Max(1, cell.ColumnSpan);
            }

            rows.Add(new TableRowModel(cells, row.IsHeader || rowIndex == 0));
            rowIndex++;
        }

        var block = new MarkdownBlock
        {
            Kind = BlockKind.Table,
            Start = SpanStart(table),
            Length = SpanLength(table),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Marker = null,
            Rows = rows,
            HasInlineHtml = rows.Any(static row => row.Cells.Any(static cell =>
                cell.Inlines.Any(static run => run.Kind == InlineKind.Html)))
        };
        context.Blocks.Add(block with { Hash = ComputeHash(block) });
    }

    private static List<InlineRun> FlattenInlines(ContainerInline? container)
    {
        var runs = new List<InlineRun>();
        if (container is not null)
        {
            Flatten(container, runs, bold: false, italic: false, strikethrough: false, url: null, title: null);
        }

        return runs;
    }

    private static void Flatten(
        ContainerInline container,
        List<InlineRun> runs,
        bool bold,
        bool italic,
        bool strikethrough,
        string? url,
        string? title)
    {
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    AddText(literal.Content.ToString(), bold, italic, strikethrough, url, title);
                    break;

                case EmphasisInline emphasis:
                {
                    var delimiter = emphasis.DelimiterChar;
                    var count = emphasis.DelimiterCount;
                    var nextBold = bold || (delimiter is '*' or '_' && count >= 2);
                    var nextItalic = italic || (delimiter is '*' or '_' && count == 1);
                    var nextStrike = strikethrough || (delimiter == '~' && count >= 2);
                    Flatten(emphasis, runs, nextBold, nextItalic, nextStrike, url, title);
                    break;
                }

                case CodeInline code:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.Code,
                        Text = code.Content,
                        Bold = bold,
                        Italic = italic,
                        Strikethrough = strikethrough,
                        Url = url,
                        Title = title
                    });
                    break;

                case LinkInline link when link.IsImage:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.Image,
                        Text = InlineText(link),
                        Url = link.Url,
                        Title = link.Title
                    });
                    break;

                case LinkInline link:
                    Flatten(link, runs, bold, italic, strikethrough, link.Url, link.Title);
                    break;

                case AutolinkInline autolink:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.Link,
                        Text = autolink.Url,
                        Url = autolink.IsEmail ? "mailto:" + autolink.Url : autolink.Url,
                        Bold = bold,
                        Italic = italic,
                        Strikethrough = strikethrough
                    });
                    break;

                case LineBreakInline lineBreak:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.LineBreak,
                        Text = "\n",
                        HardBreak = lineBreak.IsHard
                    });
                    break;

                case HtmlInline html:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.Html,
                        Text = html.Tag
                    });
                    break;

                case TaskList task:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.TaskCheckbox,
                        Checked = task.Checked,
                        Text = task.Checked ? "[x]" : "[ ]"
                    });
                    break;

                case ContainerInline nested:
                    Flatten(nested, runs, bold, italic, strikethrough, url, title);
                    break;
            }
        }

        return;

        void AddText(string text, bool isBold, bool isItalic, bool isStrike, string? linkUrl, string? linkTitle)
        {
            if (text.Length == 0)
            {
                return;
            }

            // Merge adjacent runs with the same style so a paragraph does not create one
            // Run per escaped character.
            if (runs.Count > 0)
            {
                var last = runs[^1];
                if (last.Kind == InlineKind.Text &&
                    last.Bold == isBold &&
                    last.Italic == isItalic &&
                    last.Strikethrough == isStrike &&
                    string.Equals(last.Url, linkUrl, StringComparison.Ordinal) &&
                    string.Equals(last.Title, linkTitle, StringComparison.Ordinal))
                {
                    runs[^1] = last with { Text = string.Concat(last.Text, text) };
                    return;
                }
            }

            runs.Add(new InlineRun
            {
                Kind = InlineKind.Text,
                Text = text,
                Bold = isBold,
                Italic = isItalic,
                Strikethrough = isStrike,
                Url = linkUrl,
                Title = linkTitle
            });
        }
    }

    private static string InlineText(LinkInline link)
    {
        var builder = new StringBuilder();
        foreach (var child in link)
        {
            switch (child)
            {
                case LiteralInline literal:
                    builder.Append(literal.Content.ToString());
                    break;
                case CodeInline code:
                    builder.Append(code.Content);
                    break;
                case ContainerInline nested:
                    foreach (var inner in nested)
                    {
                        if (inner is LiteralInline innerLiteral)
                        {
                            builder.Append(innerLiteral.Content.ToString());
                        }
                    }

                    break;
            }
        }

        return builder.ToString();
    }

    private static (bool IsTask, bool Checked) TakeTaskState(List<InlineRun> runs)
    {
        for (var i = 0; i < runs.Count; i++)
        {
            if (runs[i].Kind == InlineKind.TaskCheckbox)
            {
                var checkedValue = runs[i].Checked;
                runs.RemoveAt(i);
                // A leading space after the checkbox belongs to the checkbox, not the text.
                if (i < runs.Count && runs[i].Kind == InlineKind.Text && runs[i].Text.StartsWith(' '))
                {
                    var trimmed = runs[i].Text.TrimStart();
                    if (trimmed.Length == 0)
                    {
                        runs.RemoveAt(i);
                    }
                    else
                    {
                        runs[i] = runs[i] with { Text = trimmed };
                    }
                }

                return (true, checkedValue);
            }
        }

        return (false, false);
    }

    private static string NormalizeInfo(string? info)
    {
        if (string.IsNullOrWhiteSpace(info))
        {
            return string.Empty;
        }

        var language = info.Trim().Split([' ', '\t', '{'], 2)[0].Trim().ToLowerInvariant();
        return language;
    }

    private static string TrimTrailingNewline(string text) =>
        text.ReplaceLineEndings("\n").TrimEnd('\n');

    private static int SpanStart(Block block) => Math.Max(0, block.Span.Start);

    private static int SpanLength(Block block) => Math.Max(0, block.Span.Length);

    private static string ComputeHash(MarkdownBlock block)
    {
        var builder = new StringBuilder(64);
        builder.Append((int)block.Kind).Append('|')
            .Append(block.Level).Append('|')
            .Append(block.QuoteDepth).Append('|')
            .Append(block.ListDepth).Append('|')
            .Append(block.Marker).Append('|')
            .Append(block.IsOrdered).Append('|')
            .Append(block.IsLoose).Append('|')
            .Append(block.IsTask).Append('|')
            .Append(block.TaskChecked).Append('|')
            .Append(block.Info).Append('|')
            .Append(block.ImageUrl).Append('|')
            .Append(block.ImageAlt).Append('|')
            .Append(block.Text).Append('|')
            .Append(block.HeadingText).Append('|')
            .Append(BlockText.Canonical(block.Inlines)).Append('|');

        foreach (var row in block.Rows)
        {
            builder.Append(row.IsHeader ? 'H' : 'B');
            foreach (var cell in row.Cells)
            {
                builder.Append((int)cell.Alignment).Append('\u001f')
                    .Append(cell.Text).Append('\u001f')
                    .Append(BlockText.Canonical(cell.Inlines))
                    .Append('\u001e');
            }

            builder.Append('\u001d');
        }

        ulong hash = 14695981039346656037UL;
        foreach (var character in builder.ToString())
        {
            hash ^= character;
            hash *= 1099511628211UL;
        }

        return hash.ToString("x16");
    }

    private sealed class FlattenContext(List<MarkdownBlock> blocks)
    {
        public List<MarkdownBlock> Blocks { get; } = blocks;
    }

    private readonly record struct ListContext(int Depth, string? Marker, bool IsOrdered, bool IsLoose);
}
