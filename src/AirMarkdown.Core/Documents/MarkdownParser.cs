using System.Diagnostics;
using System.Globalization;
using System.Text;
using Markdig;
using Markdig.Extensions.Alerts;
using Markdig.Extensions.Abbreviations;
using Markdig.Extensions.DefinitionLists;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Extensions.Figures;
using Markdig.Extensions.Footnotes;
using Markdig.Extensions.Mathematics;
using Markdig.Extensions.SmartyPants;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Extensions.Yaml;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace AirMarkdown.Core.Documents;

/// <summary>
/// Turns Markdown source into the flat block list the preview renders. Markdig types are
/// consumed here and never leave this class.
/// </summary>
public sealed class MarkdownParser
{
    // Markdig pipelines are immutable after Build and safe to share across parses; building
    // one per parser instance used to repeat extension discovery and lookup table setup.
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePreciseSourceLocation()
        .UseMathematics()
        .UseEmphasisExtras(
            EmphasisExtraOptions.Strikethrough |
            EmphasisExtraOptions.Superscript |
            EmphasisExtraOptions.Subscript |
            EmphasisExtraOptions.Marked |
            EmphasisExtraOptions.Inserted)
        .UsePipeTables()
        .UseGridTables()
        .UseTaskLists()
        .UseAutoLinks()
        .UseEmojiAndSmiley()
        .UseSmartyPants()
        .UseCitations()
        .UseFigures()
        .UseAbbreviations()
        .UseAlertBlocks()
        .UseFootnotes()
        .UseDefinitionLists()
        .UseYamlFrontMatter()
        .Build();

    public BlockDocument Parse(string text, CancellationToken cancellationToken = default)
    {
        text ??= string.Empty;
        var stopwatch = Stopwatch.StartNew();
        var document = Markdown.Parse(text, Pipeline);
        cancellationToken.ThrowIfCancellationRequested();
        var blocks = new List<MarkdownBlock>(document.Count);
        var context = new FlattenContext(blocks, cancellationToken);

        for (var i = 0; i < document.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Visit(document[i], quoteDepth: 0, list: null, context);
        }

        AssignAnchors(blocks);
        MarkAlertStarts(blocks);
        MarkFootnoteStart(blocks);
        for (var i = 0; i < blocks.Count; i++)
        {
            blocks[i] = blocks[i] with { Hash = ComputeHash(blocks[i]) };
        }

        stopwatch.Stop();
        return new BlockDocument(blocks, text.Length, stopwatch.Elapsed.TotalMilliseconds);
    }

    private static void Visit(Block block, int quoteDepth, ListContext? list, FlattenContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        switch (block)
        {
            case AlertBlock alert:
                VisitAlert(alert, quoteDepth, list, context);
                break;

            case HeadingBlock heading:
                AddHeading(heading, quoteDepth, list, context);
                break;

            case FigureCaption caption:
                var captionRuns = FlattenInlines(caption.Inline);
                if (captionRuns.Count == 0)
                {
                    break;
                }

                // A figure caption belongs to the image that preceded it; the export turns it
                // into <figcaption> and the preview shows it under the image.
                if (context.Blocks.Count > 0 &&
                    context.Blocks[^1] is { Kind: BlockKind.Image, ImageTitle: null or "" } image)
                {
                    context.Blocks[^1] = image with { ImageTitle = BlockText.ToPlainText(captionRuns) };
                    break;
                }

                Add(context, new MarkdownBlock
                {
                    Kind = BlockKind.Paragraph,
                    Start = SpanStart(caption),
                    Length = SpanLength(caption),
                    QuoteDepth = quoteDepth,
                    ListDepth = list?.Depth ?? 0,
                    Inlines = captionRuns,
                    HasInlineHtml = HasInlineHtmlRuns(captionRuns)
                });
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

            case YamlFrontMatterBlock frontMatter:
                AddFrontMatter(frontMatter, context);
                break;

            case MathBlock math:
                AddMathBlock(math, quoteDepth, list, context);
                break;

            case FencedCodeBlock fenced:
                AddCode(fenced, quoteDepth, list, fenced.Info, context);
                break;

            case CodeBlock code:
                AddCode(code, quoteDepth, list, info: null, context);
                break;

            case ThematicBreakBlock:
                Add(context, new MarkdownBlock
                {
                    Kind = BlockKind.ThematicBreak,
                    Start = SpanStart(block),
                    Length = SpanLength(block),
                    QuoteDepth = quoteDepth,
                    ListDepth = list?.Depth ?? 0
                });
                break;

            case HtmlBlock html:
                AddHtmlBlock(html, quoteDepth, list, context);
                break;

            case FootnoteGroup footnotes:
                AddFootnotes(footnotes, quoteDepth, context);
                break;

            case DefinitionList definitionList:
                AddDefinitionList(definitionList, quoteDepth, list, context);
                break;

            case DefinitionTerm term:
                AddDefinitionTerm(term, quoteDepth, context);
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
    }

    private static void Add(FlattenContext context, MarkdownBlock block) =>
        context.Blocks.Add(block with
        {
            Alert = context.Alert,
            FootnoteNumber = context.FootnoteContinuation > 0 ? context.FootnoteContinuation : block.FootnoteNumber,
            FootnoteContinuation = context.FootnoteContinuation > 0,
            DefinitionContinuation = context.DefinitionContinuation
        });

    /// <summary>
    /// GitHub style alerts arrive as a quote with a kind; the marker line is already removed
    /// from the children by Markdig, so the blocks only need the flavour copied onto them.
    /// </summary>
    private static void VisitAlert(AlertBlock alert, int quoteDepth, ListContext? list, FlattenContext context)
    {
        var kind = ParseAlertKind(alert.Kind.ToString());
        var previous = context.Alert;
        context.Alert = kind;
        foreach (var child in alert)
        {
            Visit(child, quoteDepth + 1, list, context);
        }

        context.Alert = previous;
    }

    private static AlertKind ParseAlertKind(string? kind) => kind?.Trim().ToUpperInvariant() switch
    {
        "NOTE" => AlertKind.Note,
        "TIP" => AlertKind.Tip,
        "IMPORTANT" => AlertKind.Important,
        "WARNING" => AlertKind.Warning,
        "CAUTION" => AlertKind.Caution,
        _ => AlertKind.None
    };

    private static void AddFrontMatter(YamlFrontMatterBlock frontMatter, FlattenContext context)
    {
        Add(context, new MarkdownBlock
        {
            Kind = BlockKind.FrontMatter,
            Start = SpanStart(frontMatter),
            Length = SpanLength(frontMatter),
            Text = TrimTrailingNewline(frontMatter.Lines.ToString())
        });
    }

    private static void AddHtmlBlock(HtmlBlock html, int quoteDepth, ListContext? list, FlattenContext context)
    {
        var text = TrimTrailingNewline(html.Lines.ToString());

        // Comments are invisible where the HTML would render them; keep them out of the
        // preview instead of printing the source in the middle of the document.
        if (text.TrimStart().StartsWith("<!--", StringComparison.Ordinal))
        {
            return;
        }

        Add(context, new MarkdownBlock
        {
            Kind = BlockKind.HtmlBlock,
            Start = SpanStart(html),
            Length = SpanLength(html),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Text = text
        });
    }

    private static void AddFootnotes(FootnoteGroup group, int quoteDepth, FlattenContext context)
    {
        foreach (var child in group)
        {
            if (child is not Footnote footnote)
            {
                continue;
            }

            var number = footnote.Order > 0 ? footnote.Order : context.FootnoteCount + 1;
            var runs = new List<InlineRun>();
            var rest = new List<Block>();
            var firstConsumed = false;
            foreach (var block in footnote)
            {
                if (!firstConsumed && block is LeafBlock { Inline: not null } leaf)
                {
                    runs.AddRange(FlattenInlines(leaf.Inline));
                    firstConsumed = true;
                    continue;
                }

                rest.Add(block);
            }

            Add(context, new MarkdownBlock
            {
                Kind = BlockKind.FootnoteDefinition,
                Start = SpanStart(footnote),
                Length = SpanLength(footnote),
                QuoteDepth = quoteDepth,
                FootnoteNumber = number,
                Marker = number.ToString(CultureInfo.InvariantCulture),
                Inlines = runs,
                HasInlineHtml = HasInlineHtmlRuns(runs)
            });

            // Lists, code and further paragraphs stay in the footnote instead of being lost.
            foreach (var block in rest)
            {
                context.FootnoteContinuation = number;
                Visit(block, quoteDepth, list: null, context);
                context.FootnoteContinuation = 0;
            }

            context.FootnoteCount++;
        }
    }

    private static void AddDefinitionList(DefinitionList definitionList, int quoteDepth, ListContext? parent, FlattenContext context)
    {
        foreach (var child in definitionList)
        {
            if (child is not DefinitionItem item)
            {
                context.DefinitionContinuation = true;
                Visit(child, quoteDepth, parent, context);
                context.DefinitionContinuation = false;
                continue;
            }

            foreach (var itemChild in item)
            {
                switch (itemChild)
                {
                    case DefinitionTerm term:
                        AddDefinitionTerm(term, quoteDepth, context);
                        break;

                    case ParagraphBlock paragraph:
                        var definitionRuns = FlattenInlines(paragraph.Inline);
                        Add(context, new MarkdownBlock
                        {
                            Kind = BlockKind.DefinitionItem,
                            Start = SpanStart(paragraph),
                            Length = SpanLength(paragraph),
                            QuoteDepth = quoteDepth,
                            ListDepth = 0,
                            Inlines = definitionRuns,
                            HasInlineHtml = HasInlineHtmlRuns(definitionRuns)
                        });
                        break;

                    default:
                        // Nested lists, quotes or code under a definition stay attached to it.
                        context.DefinitionContinuation = true;
                        Visit(itemChild, quoteDepth, parent, context);
                        context.DefinitionContinuation = false;
                        break;
                }
            }
        }
    }

    private static void AddDefinitionTerm(DefinitionTerm term, int quoteDepth, FlattenContext context)
    {
        var runs = FlattenInlines(term.Inline);
        Add(context, new MarkdownBlock
        {
            Kind = BlockKind.DefinitionTerm,
            Start = SpanStart(term),
            Length = SpanLength(term),
            QuoteDepth = quoteDepth,
            Inlines = runs,
            HasInlineHtml = HasInlineHtmlRuns(runs)
        });
    }

    private static void AddHeading(HeadingBlock heading, int quoteDepth, ListContext? list, FlattenContext context)
    {
        var runs = FlattenInlines(heading.Inline);
        var (customAnchor, cssClasses) = ExtractHeadingAttributes(runs);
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
            HasInlineHtml = HasInlineHtmlRuns(runs),
            CustomAnchor = customAnchor,
            CssClasses = cssClasses
        };
        Add(context, block);
    }

    private static (string? CustomAnchor, IReadOnlyList<string> Classes) ExtractHeadingAttributes(List<InlineRun> runs)
    {
        var text = string.Concat(runs.Select(run => run.Text));
        var match = System.Text.RegularExpressions.Regex.Match(
            text,
            @"\s*\{([#.][^}]*)\}\s*$",
            System.Text.RegularExpressions.RegexOptions.None,
            TimeSpan.FromMilliseconds(100));
        if (!match.Success)
        {
            return (null, []);
        }

        string? id = null;
        var classes = new List<string>();
        foreach (var token in match.Groups[1].Value.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.StartsWith('#') && token.Length > 1)
            {
                id = token[1..];
            }
            else if (token.StartsWith('.') && token.Length > 1)
            {
                classes.Add(token[1..]);
            }
        }

        if (id is null && classes.Count == 0)
        {
            return (null, []);
        }

        var remaining = match.Length;
        for (var i = runs.Count - 1; i >= 0 && remaining > 0; i--)
        {
            var run = runs[i];
            var take = Math.Min(remaining, run.Text.Length);
            runs[i] = run with { Text = run.Text[..^take] };
            remaining -= take;
        }

        if (runs.Count > 0)
        {
            var last = runs[^1];
            runs[^1] = last with { Text = last.Text.TrimEnd() };
        }

        return (id, classes);
    }

    private static void AddParagraph(
        ParagraphBlock paragraph,
        int quoteDepth,
        ListContext? list,
        string? marker,
        FlattenContext context)
    {
        var runs = FlattenInlines(paragraph.Inline);
        if (runs.Count == 0)
        {
            // Alert markers and empty quote lines produce empty paragraphs; they would render
            // as blank tinted boxes.
            return;
        }

        var task = TakeTaskState(runs);
        var significant = runs.Where(static run =>
            run.Kind != InlineKind.Text || !string.IsNullOrWhiteSpace(run.Text)).ToArray();

        // A paragraph that contains exactly one image is an image block: it can be laid
        // out at text width instead of being squeezed into the inline flow.
        if (list is null && !task.IsTask && significant.Length == 1 &&
            significant[0] is { Kind: InlineKind.Math, DisplayMath: true } displayMath)
        {
            Add(context, new MarkdownBlock
            {
                Kind = BlockKind.MathBlock,
                Start = SpanStart(paragraph),
                Length = SpanLength(paragraph),
                QuoteDepth = quoteDepth,
                ListDepth = list?.Depth ?? 0,
                Marker = marker,
                Info = "math",
                Text = displayMath.Text,
                Inlines = [displayMath]
            });
            return;
        }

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
                ImageTitle = image.Title,
                ImageLink = image.LinkUrl,
                ImageWidth = image.ImageWidth,
                ImageWidthPercent = image.ImageWidthPercent,
                ImageHeight = image.ImageHeight,
                ImageAlignment = image.ImageAlignment,
                Inlines = [image]
            };
            Add(context, imageBlock);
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
            HasInlineHtml = HasInlineHtmlRuns(runs)
        };
        Add(context, block);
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
        var kind = language switch
        {
            "math" or "latex" or "tex" => BlockKind.MathBlock,
            "mermaid" => BlockKind.MermaidBlock,
            _ => BlockKind.CodeBlock
        };
        var value = new MarkdownBlock
        {
            Kind = kind,
            Start = SpanStart(block),
            Length = SpanLength(block),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Marker = null,
            Info = language,
            Text = text
        };
        Add(context, value);
    }

    private static void AddMathBlock(
        MathBlock math,
        int quoteDepth,
        ListContext? list,
        FlattenContext context)
    {
        Add(context, new MarkdownBlock
        {
            Kind = BlockKind.MathBlock,
            Start = SpanStart(math),
            Length = SpanLength(math),
            QuoteDepth = quoteDepth,
            ListDepth = list?.Depth ?? 0,
            Marker = null,
            Info = "math",
            Text = TrimTrailingNewline(math.Lines.ToString())
        });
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
                cell.Inlines.Any(static run => run.Kind == InlineKind.Html && !IsLineBreakTag(run.Text))))
        };
        Add(context, block);
    }

    private static List<InlineRun> FlattenInlines(ContainerInline? container)
    {
        var runs = new List<InlineRun>();
        if (container is not null)
        {
            Flatten(container, runs, default);
        }

        ApplyInlineHtmlTags(runs);
        ApplyImageAttributes(runs);
        return runs;
    }

    private static readonly HashSet<string> SupportedInlineTags =
        new(StringComparer.OrdinalIgnoreCase) { "mark", "sub", "sup", "kbd", "u", "s", "del" };

    /// <summary>
    /// Turns paired inline HTML tags (&lt;mark&gt;, &lt;sub&gt;, &lt;sup&gt;, &lt;kbd&gt;,
    /// &lt;u&gt;, &lt;s&gt;, &lt;del&gt;) into run styles. Unknown tags stay as text runs and
    /// keep the "inline HTML is not rendered" hint.
    /// </summary>
    private static void ApplyInlineHtmlTags(List<InlineRun> runs)
    {
        var open = new List<string>();
        for (var index = 0; index < runs.Count; index++)
        {
            var run = runs[index];
            if (run.Kind != InlineKind.Html)
            {
                if (open.Count > 0)
                {
                    runs[index] = run with
                    {
                        Marked = run.Marked || open.Contains("mark"),
                        Superscript = run.Superscript || open.Contains("sup"),
                        Subscript = run.Subscript || open.Contains("sub"),
                        Underline = run.Underline || open.Contains("u"),
                        Strikethrough = run.Strikethrough || open.Contains("s") || open.Contains("del"),
                        Keyboard = run.Keyboard || open.Contains("kbd")
                    };
                }

                continue;
            }

            var tag = run.Text.Trim();
            var closing = tag.StartsWith("</", StringComparison.Ordinal);
            var name = tag.Trim('<', '>', '/').Split(' ', '\t')[0];
            if (!SupportedInlineTags.Contains(name))
            {
                continue;
            }

            if (closing)
            {
                var last = open.LastIndexOf(name);
                if (last >= 0)
                {
                    open.RemoveAt(last);
                }
            }
            else if (!tag.EndsWith("/>", StringComparison.Ordinal))
            {
                open.Add(name);
            }

            runs.RemoveAt(index);
            index--;
        }
    }

    /// <summary>Attaches a trailing <c>{width=120 height=80 align=center}</c> to the image.</summary>
    private static void ApplyImageAttributes(List<InlineRun> runs)
    {
        for (var i = 0; i + 1 < runs.Count; i++)
        {
            if (runs[i].Kind != InlineKind.Image || runs[i + 1].Kind != InlineKind.Text)
            {
                continue;
            }

            var text = runs[i + 1].Text;
            if (text.Length < 3 || text[0] != '{')
            {
                continue;
            }

            var close = text.IndexOf('}');
            if (close <= 1)
            {
                continue;
            }

            var width = 0;
            var widthPercent = 0;
            var height = 0;
            var alignment = TableColumnAlignment.None;
            var recognized = false;
            foreach (var part in text[1..close].Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
            {
                var equals = part.IndexOf('=');
                if (equals <= 0)
                {
                    continue;
                }

                var key = part[..equals].Trim().ToLowerInvariant();
                var value = part[(equals + 1)..].Trim().Trim('"', '\'').ToLowerInvariant();
                switch (key)
                {
                    case "width" when TryParsePercent(value, out var parsedPercent):
                        widthPercent = parsedPercent;
                        recognized = true;
                        break;
                    case "width" when TryParsePixels(value, out var parsedWidth) && parsedWidth > 0:
                        width = parsedWidth;
                        recognized = true;
                        break;
                    case "height" when TryParsePixels(value, out var parsedHeight) && parsedHeight > 0:
                        height = parsedHeight;
                        recognized = true;
                        break;
                    case "align":
                        alignment = value switch
                        {
                            "left" => TableColumnAlignment.Left,
                            "center" => TableColumnAlignment.Center,
                            "right" => TableColumnAlignment.Right,
                            _ => TableColumnAlignment.None
                        };
                        recognized = true;
                        break;
                }
            }

            if (!recognized)
            {
                continue;
            }

            runs[i] = runs[i] with
            {
                ImageWidth = width,
                ImageWidthPercent = widthPercent,
                ImageHeight = height,
                ImageAlignment = alignment
            };

            var rest = text[(close + 1)..];
            if (rest.Length == 0)
            {
                runs.RemoveAt(i + 1);
            }
            else
            {
                runs[i + 1] = runs[i + 1] with { Text = rest };
            }
        }
    }

    private static bool TryParsePixels(string value, out int pixels)
    {
        var trimmed = value.TrimEnd('p', 'x');
        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out pixels);
    }

    private static bool TryParsePercent(string value, out int percent)
    {
        percent = 0;
        if (!value.EndsWith('%'))
        {
            return false;
        }

        return int.TryParse(value[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out percent) &&
               percent is > 0 and <= 100;
    }

    private static void Flatten(ContainerInline container, List<InlineRun> runs, RunStyle style)
    {
        foreach (var inline in container)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    AddText(literal.Content.ToString(), style);
                    break;

                case EmphasisInline emphasis:
                {
                    var delimiter = emphasis.DelimiterChar;
                    var count = emphasis.DelimiterCount;
                    var next = style with
                    {
                        Bold = style.Bold || (delimiter is '*' or '_' && count >= 2),
                        Italic = style.Italic || (delimiter is '*' or '_' && count == 1),
                        Strikethrough = style.Strikethrough || (delimiter == '~' && count >= 2),
                        Subscript = style.Subscript || (delimiter == '~' && count == 1),
                        Superscript = style.Superscript || delimiter == '^',
                        Marked = style.Marked || (delimiter == '=' && count >= 2),
                        Inserted = style.Inserted || (delimiter == '+' && count >= 2)
                    };
                    Flatten(emphasis, runs, next);
                    break;
                }

                case CodeInline code:
                    runs.Add(NewRun(InlineKind.Code, code.Content, style));
                    break;

                case MathInline math:
                    runs.Add(NewRun(InlineKind.Math, math.Content.ToString(), style) with
                    {
                        DisplayMath = math.DelimiterCount >= 2
                    });
                    break;

                case LinkInline link when link.IsImage:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.Image,
                        Text = InlineText(link),
                        Url = link.Url,
                        LinkUrl = style.Url,
                        Title = link.Title ?? style.Title
                    });
                    break;

                case LinkInline link:
                    Flatten(link, runs, style with { Url = link.Url, Title = link.Title });
                    break;

                case AutolinkInline autolink:
                    runs.Add(NewRun(
                        InlineKind.Link,
                        autolink.Url,
                        style with { Url = autolink.IsEmail ? "mailto:" + autolink.Url : autolink.Url }));
                    break;

                case LineBreakInline lineBreak:
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.LineBreak,
                        Text = "\n",
                        HardBreak = lineBreak.IsHard
                    });
                    break;

                case SmartyPant pant:
                    runs.Add(NewRun(InlineKind.Text, pant.Type switch
                    {
                        SmartyPantType.LeftDoubleQuote => "“",
                        SmartyPantType.RightDoubleQuote => "”",
                        SmartyPantType.DoubleQuote => "”",
                        SmartyPantType.LeftQuote => "‘",
                        SmartyPantType.RightQuote => "’",
                        SmartyPantType.Quote => "’",
                        SmartyPantType.LeftAngleQuote => "«",
                        SmartyPantType.RightAngleQuote => "»",
                        SmartyPantType.Ellipsis => "…",
                        SmartyPantType.Dash2 => "–",
                        SmartyPantType.Dash3 => "—",
                        _ => string.Empty
                    }, style));
                    break;

                case AbbreviationInline abbreviation:
                    var abbr = abbreviation.Abbreviation;
                    var abbreviationText = abbr?.Label?.ToString() ?? string.Empty;
                    runs.Add(NewRun(InlineKind.Text, abbreviationText, style) with
                    {
                        Title = abbr?.Text.ToString(),
                        Abbreviation = true
                    });
                    break;

                case HtmlInline html:
                    // Comments never render in HTML; showing the source would just add noise.
                    if (html.Tag.StartsWith("<!--", StringComparison.Ordinal))
                    {
                        break;
                    }

                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.Html,
                        Text = html.Tag
                    });
                    break;

                case FootnoteLink footnoteLink:
                    if (footnoteLink.IsBackLink)
                    {
                        break;
                    }

                    var number = footnoteLink.Index;
                    runs.Add(new InlineRun
                    {
                        Kind = InlineKind.FootnoteRef,
                        Text = number.ToString(CultureInfo.InvariantCulture),
                        Url = "#fn" + number.ToString(CultureInfo.InvariantCulture)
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
                    Flatten(nested, runs, style);
                    break;
            }
        }

        return;

        static InlineRun NewRun(InlineKind kind, string text, RunStyle runStyle) => new()
        {
            Kind = kind,
            Text = text,
            Bold = runStyle.Bold,
            Italic = runStyle.Italic,
            Strikethrough = runStyle.Strikethrough,
            Superscript = runStyle.Superscript,
            Subscript = runStyle.Subscript,
            Marked = runStyle.Marked,
            Inserted = runStyle.Inserted,
            Url = runStyle.Url,
            Title = runStyle.Title
        };

        void AddText(string text, RunStyle textStyle)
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
                    last.Bold == textStyle.Bold &&
                    last.Italic == textStyle.Italic &&
                    last.Strikethrough == textStyle.Strikethrough &&
                    last.Superscript == textStyle.Superscript &&
                    last.Subscript == textStyle.Subscript &&
                    last.Marked == textStyle.Marked &&
                    last.Inserted == textStyle.Inserted &&
                    string.Equals(last.Url, textStyle.Url, StringComparison.Ordinal) &&
                    string.Equals(last.Title, textStyle.Title, StringComparison.Ordinal))
                {
                    runs[^1] = last with { Text = string.Concat(last.Text, text) };
                    return;
                }
            }

            runs.Add(NewRun(InlineKind.Text, text, textStyle));
        }
    }

    private static bool HasInlineHtmlRuns(IReadOnlyList<InlineRun> runs) =>
        runs.Any(static run => run.Kind == InlineKind.Html && !IsLineBreakTag(run.Text));

    internal static bool IsLineBreakTag(string tag) =>
        tag.Trim().ToLowerInvariant() is "<br>" or "<br/>" or "<br />";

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
        var hash = 14695981039346656037UL;
        AppendInt(ref hash, (int)block.Kind);
        AppendInt(ref hash, block.Level);
        AppendInt(ref hash, block.QuoteDepth);
        AppendInt(ref hash, block.ListDepth);
        AppendString(ref hash, block.Marker);
        AppendBool(ref hash, block.IsOrdered);
        AppendBool(ref hash, block.IsLoose);
        AppendBool(ref hash, block.IsTask);
        AppendBool(ref hash, block.TaskChecked);
        AppendString(ref hash, block.Info);
        AppendString(ref hash, block.ImageUrl);
        AppendString(ref hash, block.ImageAlt);
        AppendString(ref hash, block.ImageTitle);
        AppendString(ref hash, block.Text);
        AppendString(ref hash, block.HeadingText);
        AppendInt(ref hash, (int)block.Alert);
        AppendBool(ref hash, block.AlertStart);
        AppendBool(ref hash, block.AlertEnd);
        AppendString(ref hash, block.Anchor);
        AppendInt(ref hash, block.FootnoteNumber);
        AppendBool(ref hash, block.FootnoteStart);
        AppendBool(ref hash, block.FootnoteContinuation);
        AppendBool(ref hash, block.DefinitionContinuation);
        AppendString(ref hash, block.ImageLink);
        AppendInt(ref hash, block.ImageWidth);
        AppendInt(ref hash, block.ImageHeight);
        AppendInt(ref hash, block.ImageWidthPercent);
        AppendInt(ref hash, (int)block.ImageAlignment);
        AppendRuns(ref hash, block.Inlines);

        foreach (var row in block.Rows)
        {
            AppendBool(ref hash, row.IsHeader);
            foreach (var cell in row.Cells)
            {
                AppendInt(ref hash, (int)cell.Alignment);
                AppendString(ref hash, cell.Text);
                AppendRuns(ref hash, cell.Inlines);
                AppendInt(ref hash, 0x1E);
            }

            AppendInt(ref hash, 0x1D);
        }

        return hash.ToString("x16");

        static void AppendByte(ref ulong state, byte value)
        {
            state ^= value;
            state *= 1099511628211UL;
        }

        static void AppendInt(ref ulong state, int value)
        {
            AppendByte(ref state, (byte)value);
            AppendByte(ref state, (byte)(value >> 8));
            AppendByte(ref state, (byte)(value >> 16));
            AppendByte(ref state, (byte)(value >> 24));
        }

        static void AppendBool(ref ulong state, bool value) => AppendByte(ref state, value ? (byte)1 : (byte)0);

        static void AppendString(ref ulong state, string? value)
        {
            if (value is null)
            {
                AppendInt(ref state, -1);
                return;
            }

            AppendInt(ref state, value.Length);
            foreach (var character in value)
            {
                AppendByte(ref state, (byte)character);
                AppendByte(ref state, (byte)(character >> 8));
            }
        }

        static void AppendRuns(ref ulong state, IReadOnlyList<InlineRun> runs)
        {
            AppendInt(ref state, runs.Count);
            foreach (var run in runs)
            {
                AppendInt(ref state, (int)run.Kind);
                AppendBool(ref state, run.Bold);
                AppendBool(ref state, run.Italic);
                AppendBool(ref state, run.Strikethrough);
                AppendBool(ref state, run.Superscript);
                AppendBool(ref state, run.Subscript);
                AppendBool(ref state, run.Marked);
                AppendBool(ref state, run.Inserted);
                AppendBool(ref state, run.Underline);
                AppendBool(ref state, run.Keyboard);
                AppendBool(ref state, run.Abbreviation);
                AppendBool(ref state, run.HardBreak);
                AppendBool(ref state, run.Checked);
                AppendBool(ref state, run.DisplayMath);
                AppendString(ref state, run.Url);
                AppendString(ref state, run.LinkUrl);
                AppendInt(ref state, run.ImageWidth);
                AppendInt(ref state, run.ImageHeight);
                AppendInt(ref state, run.ImageWidthPercent);
                AppendInt(ref state, (int)run.ImageAlignment);
                AppendString(ref state, run.Text);
                AppendInt(ref state, 0x1E);
            }
        }
    }

    /// <summary>
    /// Gives every heading a unique URL fragment. The slug is lowercase, punctuation is
    /// dropped and whitespace collapses to a dash, which is what GitHub style anchors look
    /// like; duplicates get -2, -3 and so on.
    /// </summary>
    private static void AssignAnchors(List<MarkdownBlock> blocks)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].Kind != BlockKind.Heading)
            {
                continue;
            }

            var slug = !string.IsNullOrWhiteSpace(blocks[i].CustomAnchor)
                ? blocks[i].CustomAnchor!
                : Slug(blocks[i].HeadingText);
            if (used.TryGetValue(slug, out var count))
            {
                used[slug] = count + 1;
                slug = slug + "-" + (count + 1).ToString(CultureInfo.InvariantCulture);
            }
            else
            {
                used[slug] = 1;
            }

            blocks[i] = blocks[i] with { Anchor = slug };
        }
    }

    internal static string Slug(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return "section";
        }

        var builder = new StringBuilder(text.Length);
        var pendingDash = false;
        foreach (var rune in text.Trim().EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune))
            {
                if (pendingDash && builder.Length > 0)
                {
                    builder.Append('-');
                }

                pendingDash = false;
                foreach (var character in rune.ToString().ToLowerInvariant())
                {
                    builder.Append(character);
                }
            }
            else if (rune.Value is '-' or '_')
            {
                builder.Append((char)rune.Value);
                pendingDash = false;
            }
            else
            {
                pendingDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        return slug.Length == 0 ? "section" : slug;
    }

    private static void MarkAlertStarts(List<MarkdownBlock> blocks)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            var block = blocks[i];
            if (block.Alert == AlertKind.None)
            {
                continue;
            }

            var previous = i > 0 ? blocks[i - 1] : null;
            var starts = previous is null || previous.Alert != block.Alert;
            if (starts)
            {
                blocks[i] = blocks[i] with { AlertStart = true };
            }

            var next = i + 1 < blocks.Count ? blocks[i + 1] : null;
            var ends = next is null || next.Alert != block.Alert;
            if (ends)
            {
                blocks[i] = blocks[i] with { AlertEnd = true };
            }
        }
    }

    private static void MarkFootnoteStart(List<MarkdownBlock> blocks)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            if (blocks[i].Kind == BlockKind.FootnoteDefinition)
            {
                blocks[i] = blocks[i] with { FootnoteStart = true };
                return;
            }
        }
    }

    private sealed class FlattenContext(List<MarkdownBlock> blocks, CancellationToken cancellationToken)
    {
        public List<MarkdownBlock> Blocks { get; } = blocks;

        public CancellationToken CancellationToken { get; } = cancellationToken;

        /// <summary>Set while flattening the children of a GitHub style alert.</summary>
        public AlertKind Alert { get; set; }

        public int FootnoteCount { get; set; }

        /// <summary>Non-zero while flattening extra blocks that belong to a footnote.</summary>
        public int FootnoteContinuation { get; set; }

        /// <summary>True while flattening blocks nested under a definition item.</summary>
        public bool DefinitionContinuation { get; set; }
    }

    private readonly record struct ListContext(int Depth, string? Marker, bool IsOrdered, bool IsLoose);

    private readonly record struct RunStyle(
        bool Bold,
        bool Italic,
        bool Strikethrough,
        bool Superscript,
        bool Subscript,
        bool Marked,
        bool Inserted,
        string? Url,
        string? Title);
}
