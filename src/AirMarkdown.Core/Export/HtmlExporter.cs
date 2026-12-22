using System.Globalization;
using System.Text;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;
using AirMarkdown.Core.Rendering;

namespace AirMarkdown.Core.Export;

public sealed record HtmlExportOptions(
    string FallbackTitle,
    string Language,
    string DocumentDirectory,
    string OutputDirectory,
    long MaxEmbeddedImageBytes = 5L * 1024 * 1024);

public sealed record HtmlExportResult(
    string Html,
    int EmbeddedImageCount,
    int LinkedImageCount,
    int PlaceholderCount,
    bool ImagesFellBackToRelative);

/// <summary>
/// Exports the block model as one offline HTML file: inline CSS, inline images (when
/// small enough), no scripts and no external requests. The same tokens as the desktop
/// theme are used, with prefers-color-scheme for light and dark.
/// </summary>
public static class HtmlExporter
{
    public static HtmlExportResult Export(
        BlockDocument document,
        HtmlExportOptions options,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(options);

        var imageState = new ImageState(options);
        var writer = new HtmlWriter(options, imageState);
        writer.Write(document.Blocks, cancellationToken);

        var title = FindTitle(document) ?? options.FallbackTitle;
        var html = ComposeHtml(title, options.Language, writer.Body);
        return new HtmlExportResult(
            html,
            imageState.EmbeddedCount,
            imageState.LinkedCount,
            imageState.PlaceholderCount,
            imageState.FellBackToRelative);
    }

    /// <summary>
    /// Writes the flat block list with the containers HTML actually needs: nested
    /// <c>ul</c>/<c>ol</c> instead of a CSS depth, <c>dl</c>/<c>dt</c>/<c>dd</c> across the
    /// flat definition blocks, one <c>li</c> per footnote, and one <c>div</c> per alert run.
    /// </summary>
    private sealed class HtmlWriter
    {
        private readonly HtmlExportOptions _options;
        private readonly ImageState _images;
        private readonly StringBuilder _html = new();
        private readonly Stack<bool> _lists = [];
        private readonly List<bool> _openItems = [];
        private bool _definitionListOpen;
        private bool _definitionItemOpen;
        private bool _footnotesOpen;
        private bool _footnoteItemOpen;
        private int _footnoteItemNumber;
        private AlertKind _alert;

        public HtmlWriter(HtmlExportOptions options, ImageState images)
        {
            _options = options;
            _images = images;
        }

        public string Body => _html.ToString();

        public void Write(IReadOnlyList<MarkdownBlock> blocks, CancellationToken cancellationToken)
        {
            foreach (var block in blocks)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WriteBlock(block);
            }

            CloseAlert();
            CloseFootnotes();
            CloseDefinitionList();
            CloseListsTo(0);
        }

        private void WriteBlock(MarkdownBlock block)
        {
            if (_alert != AlertKind.None && (block.Alert != _alert || block.AlertStart))
            {
                CloseAlert();
            }

            var isFootnote = block.Kind == BlockKind.FootnoteDefinition || block.FootnoteContinuation;
            var isDefinition = block.Kind is BlockKind.DefinitionTerm or BlockKind.DefinitionItem ||
                               block.DefinitionContinuation;

            if (_footnotesOpen && !isFootnote)
            {
                CloseFootnotes();
            }

            if (_definitionListOpen && !isDefinition)
            {
                CloseDefinitionList();
            }

            var insideList = block.Kind == BlockKind.ListItem || block.ListDepth > 0;
            if (!insideList && _lists.Count > 0)
            {
                CloseListsTo(0);
            }

            if (block.Kind == BlockKind.FrontMatter)
            {
                return;
            }

            if (block.AlertStart)
            {
                OpenAlert(block.Alert);
            }

            switch (block.Kind)
            {
                case BlockKind.DefinitionTerm:
                    CloseDefinitionItem();
                    if (!_definitionListOpen)
                    {
                        _html.Append("<dl class=\"definition-list\">\n");
                        _definitionListOpen = true;
                    }

                    _html.Append("<dt class=\"block\">")
                        .Append(RenderInlines(block.Inlines, _options, _images))
                        .Append("</dt>\n");
                    return;

                case BlockKind.DefinitionItem:
                    CloseDefinitionItem();
                    if (!_definitionListOpen)
                    {
                        _html.Append("<dl class=\"definition-list\">\n");
                        _definitionListOpen = true;
                    }

                    _html.Append("<dd class=\"block\">")
                        .Append(RenderInlines(block.Inlines, _options, _images))
                        .Append('\n');
                    _definitionItemOpen = true;
                    return;

                case BlockKind.FootnoteDefinition:
                    OpenFootnotes();
                    CloseFootnoteItem();
                    _html.Append("<li id=\"fn").Append(block.FootnoteNumber)
                        .Append("\" class=\"footnote\"><span class=\"footnote-number\">")
                        .Append(block.FootnoteNumber).Append(".</span> ")
                        .Append(RenderInlines(block.Inlines, _options, _images))
                        .Append('\n');
                    _footnoteItemOpen = true;
                    _footnoteItemNumber = block.FootnoteNumber;
                    return;
            }

            if (block.DefinitionContinuation && _definitionItemOpen)
            {
                WriteNested(block);
                return;
            }

            if (block.FootnoteContinuation && _footnoteItemOpen)
            {
                WriteNested(block);
                return;
            }

            if (block.Kind == BlockKind.ListItem)
            {
                WriteListItem(block);
                return;
            }

            if (block.ListDepth > 0 && _lists.Count > 0 && _openItems[^1])
            {
                AppendBlock(_html, block, _options, _images);
                return;
            }

            AppendBlock(_html, block, _options, _images);
        }

        private void WriteNested(MarkdownBlock block)
        {
            if (block.Kind == BlockKind.ListItem)
            {
                WriteListItem(block);
                return;
            }

            AppendBlock(_html, block, _options, _images);
        }

        private void WriteListItem(MarkdownBlock block)
        {
            var depth = Math.Max(1, block.ListDepth);
            CloseListsTo(depth);

            while (_lists.Count < depth)
            {
                OpenList(block.IsOrdered, block.Marker);
            }

            if (_lists.Peek() != block.IsOrdered)
            {
                if (_openItems[^1])
                {
                    _html.Append("</li>\n");
                    _openItems[^1] = false;
                }

                _html.Append(_lists.Peek() ? "</ol>\n" : "</ul>\n");
                _lists.Pop();
                _openItems.RemoveAt(_openItems.Count - 1);
                OpenList(block.IsOrdered, block.Marker);
            }

            if (_openItems[^1])
            {
                _html.Append("</li>\n");
            }

            _html.Append("<li>");
            _openItems[^1] = true;
            if (block.IsLoose)
            {
                _html.Append("<p>");
            }

            if (block.IsTask)
            {
                _html.Append("<input type=\"checkbox\" disabled")
                    .Append(block.TaskChecked ? " checked" : string.Empty)
                    .Append(" class=\"task\">");
            }

            _html.Append(RenderInlines(block.Inlines, _options, _images));
            if (block.IsLoose)
            {
                _html.Append("</p>");
            }

            _html.Append('\n');
            if (block.HasInlineHtml)
            {
                AppendHint(_html, HintHtmlNotRendered(_options.Language));
            }
        }

        private void OpenList(bool ordered, string? marker)
        {
            if (ordered)
            {
                var start = ParseOrderedStart(marker);
                if (start > 1)
                {
                    _html.Append("<ol start=\"").Append(start).Append("\">\n");
                }
                else
                {
                    _html.Append("<ol>\n");
                }
            }
            else
            {
                _html.Append("<ul>\n");
            }

            _lists.Push(ordered);
            _openItems.Add(false);
        }

        private static int ParseOrderedStart(string? marker)
        {
            if (string.IsNullOrEmpty(marker))
            {
                return 1;
            }

            var digits = new string(marker.TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, out var start) ? start : 1;
        }

        private void CloseListsTo(int depth)
        {
            while (_lists.Count > depth)
            {
                if (_openItems[^1])
                {
                    _html.Append("</li>\n");
                    _openItems[^1] = false;
                }

                _html.Append(_lists.Peek() ? "</ol>\n" : "</ul>\n");
                _lists.Pop();
                _openItems.RemoveAt(_openItems.Count - 1);
            }
        }

        private void OpenAlert(AlertKind kind)
        {
            _html.Append("<div class=\"alert alert-").Append(AlertClass(kind)).Append("\">\n");
            _html.Append("<p class=\"alert-label\">")
                .Append(Escape(AlertLabel(kind, _options.Language)))
                .Append("</p>\n");
            _alert = kind;
        }

        private void CloseAlert()
        {
            if (_alert == AlertKind.None)
            {
                return;
            }

            _html.Append("</div>\n");
            _alert = AlertKind.None;
        }

        private void OpenFootnotes()
        {
            if (_footnotesOpen)
            {
                return;
            }

            _html.Append("<section class=\"footnotes\"><h2>")
                .Append(Escape(FootnotesLabel(_options.Language)))
                .Append("</h2><ol>\n");
            _footnotesOpen = true;
        }

        private void CloseFootnoteItem()
        {
            CloseListsTo(0);
            if (!_footnoteItemOpen)
            {
                return;
            }

            if (_images.HasFootnoteReference(_footnoteItemNumber))
            {
                _html.Append("<a class=\"footnote-back\" href=\"#fnref")
                    .Append(_footnoteItemNumber).Append("\" aria-label=\"back\">↩</a>");
            }

            _html.Append("</li>\n");
            _footnoteItemOpen = false;
        }

        private void CloseFootnotes()
        {
            CloseFootnoteItem();
            if (!_footnotesOpen)
            {
                return;
            }

            _html.Append("</ol></section>\n");
            _footnotesOpen = false;
        }

        private void CloseDefinitionItem()
        {
            CloseListsTo(0);
            if (!_definitionItemOpen)
            {
                return;
            }

            _html.Append("</dd>\n");
            _definitionItemOpen = false;
        }

        private void CloseDefinitionList()
        {
            CloseDefinitionItem();
            if (!_definitionListOpen)
            {
                return;
            }

            _html.Append("</dl>\n");
            _definitionListOpen = false;
        }
    }

    /// <summary>Reads a plain <c>title: ...</c> line out of YAML front matter.</summary>
    private static string? FrontMatterTitle(string? frontMatter)
    {
        if (string.IsNullOrWhiteSpace(frontMatter))
        {
            return null;
        }

        foreach (var line in frontMatter.ReplaceLineEndings("\n").Split('\n'))
        {
            var trimmed = line.Trim();
            if (!trimmed.StartsWith("title:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var value = trimmed["title:".Length..].Trim().Trim('"', '\'');
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }

        return null;
    }

    private static string FootnotesLabel(string language) => language == "zh-CN" ? "脚注" : "Footnotes";

    private static string AlertLabel(AlertKind kind, string language) => language == "zh-CN"
        ? kind switch
        {
            AlertKind.Note => "注意",
            AlertKind.Tip => "提示",
            AlertKind.Important => "重要",
            AlertKind.Warning => "警告",
            AlertKind.Caution => "小心",
            _ => "注意"
        }
        : kind switch
        {
            AlertKind.Note => "NOTE",
            AlertKind.Tip => "TIP",
            AlertKind.Important => "IMPORTANT",
            AlertKind.Warning => "WARNING",
            AlertKind.Caution => "CAUTION",
            _ => "NOTE"
        };

    private static string AlertClass(AlertKind kind) => kind switch
    {
        AlertKind.Tip => "tip",
        AlertKind.Important => "important",
        AlertKind.Warning => "warning",
        AlertKind.Caution => "caution",
        _ => "note"
    };

    private static string? FindTitle(BlockDocument document)
    {
        foreach (var block in document.Blocks)
        {
            if (block.Kind == BlockKind.FrontMatter)
            {
                var frontMatterTitle = FrontMatterTitle(block.Text);
                if (frontMatterTitle is not null)
                {
                    return frontMatterTitle;
                }
            }
        }

        foreach (var block in document.Blocks)
        {
            if (block.Kind == BlockKind.Heading && block.Level == 1 &&
                !string.IsNullOrWhiteSpace(block.HeadingText))
            {
                return block.HeadingText;
            }
        }

        return null;
    }

    private static void AppendBlock(
        StringBuilder html,
        MarkdownBlock block,
        HtmlExportOptions options,
        ImageState images)
    {
        var classes = new List<string> { "block" };
        if (block.QuoteDepth > 0 && block.Alert == AlertKind.None)
        {
            classes.Add("quote");
            classes.Add("q" + Math.Min(block.QuoteDepth, 6));
        }

        if (block.ListDepth > 0)
        {
            classes.Add("list-depth");
        }

        var style = block.ListDepth > 0
            ? $" style=\"--list-depth:{Math.Min(block.ListDepth, 12)}\""
            : string.Empty;
        classes.AddRange(block.CssClasses);
        var classAttribute = string.Join(' ', classes);

        switch (block.Kind)
        {
            case BlockKind.Heading:
                html.Append("<h").Append(block.Level);
                if (!string.IsNullOrEmpty(block.Anchor))
                {
                    html.Append(" id=\"").Append(EscapeAttribute(block.Anchor)).Append('"');
                }

                html.Append(" class=\"").Append(classAttribute)
                    .Append("\"").Append(style).Append('>')
                    .Append(RenderInlines(block.Inlines, options, images))
                    .Append("</h").Append(block.Level).Append(">\n");
                break;

            case BlockKind.Paragraph:
                AppendParagraph(html, block, classAttribute, style, options, images);
                break;

            case BlockKind.ListItem:
                AppendListItem(html, block, options, images);
                break;

            case BlockKind.CodeBlock:
                AppendCodeBlock(html, block, classAttribute, style);
                break;

            case BlockKind.MathBlock:
                AppendMathBlock(html, block, classAttribute, style, options);
                break;

            case BlockKind.MermaidBlock:
                AppendMermaidBlock(html, block, classAttribute, style, options);
                break;

            case BlockKind.Table:
                AppendTable(html, block, classAttribute, style, options, images);
                break;

            case BlockKind.ThematicBreak:
                html.Append("<hr class=\"").Append(classAttribute).Append("\"").Append(style).Append(">\n");
                break;

            case BlockKind.HtmlBlock:
                html.Append("<pre class=\"").Append(classAttribute).Append(" raw-html\"").Append(style).Append('>')
                    .Append(Escape(block.Text))
                    .Append("</pre>\n");
                AppendHint(html, HintHtmlNotRendered(options.Language));
                break;

            case BlockKind.Image:
                AppendImage(
                    html,
                    block.ImageUrl,
                    block.ImageAlt,
                    block.ImageTitle,
                    block.ImageLink,
                    block.ImageWidth,
                    block.ImageWidthPercent,
                    block.ImageHeight,
                    block.ImageAlignment,
                    classAttribute,
                    style,
                    options,
                    images);
                break;

            case BlockKind.FootnoteDefinition:
                html.Append("<li id=\"fn").Append(block.FootnoteNumber).Append("\" class=\"footnote\">")
                    .Append("<span class=\"footnote-number\">").Append(block.FootnoteNumber).Append(".</span> ")
                    .Append(RenderInlines(block.Inlines, options, images))
                    .Append("</li>\n");
                break;

            case BlockKind.DefinitionTerm:
                html.Append("<dt class=\"").Append(classAttribute).Append("\"").Append(style).Append('>')
                    .Append(RenderInlines(block.Inlines, options, images))
                    .Append("</dt>\n");
                break;

            case BlockKind.DefinitionItem:
                html.Append("<dd class=\"").Append(classAttribute).Append("\"").Append(style).Append('>')
                    .Append(RenderInlines(block.Inlines, options, images))
                    .Append("</dd>\n");
                break;

            case BlockKind.FrontMatter:
                break;
        }
    }

    private static void AppendParagraph(
        StringBuilder html,
        MarkdownBlock block,
        string classes,
        string style,
        HtmlExportOptions options,
        ImageState images)
    {
        html.Append("<p class=\"").Append(classes).Append("\"").Append(style).Append('>')
            .Append(RenderInlines(block.Inlines, options, images))
            .Append("</p>\n");
        if (block.HasInlineHtml)
        {
            AppendHint(html, HintHtmlNotRendered(options.Language));
        }
    }

    private static void AppendListItem(
        StringBuilder html,
        MarkdownBlock block,
        HtmlExportOptions options,
        ImageState images)
    {
        var depth = Math.Max(1, block.ListDepth);
        html.Append("<div class=\"li q").Append(Math.Min(block.QuoteDepth, 6))
            .Append("\" style=\"--list-depth:").Append(depth).Append("\">");
        if (!string.IsNullOrEmpty(block.Marker))
        {
            html.Append("<span class=\"marker\">").Append(Escape(block.Marker)).Append("</span>");
        }

        html.Append("<div class=\"li-body\">");
        if (block.IsTask)
        {
            html.Append("<input type=\"checkbox\" disabled")
                .Append(block.TaskChecked ? " checked" : string.Empty)
                .Append(" class=\"task\">");
        }

        html.Append(RenderInlines(block.Inlines, options, images)).Append("</div></div>\n");
        if (block.HasInlineHtml)
        {
            AppendHint(html, HintHtmlNotRendered(options.Language));
        }
    }

    private static void AppendCodeBlock(StringBuilder html, MarkdownBlock block, string classes, string style)
    {
        html.Append("<pre class=\"").Append(classes).Append(" code\"").Append(style).Append("><code");
        if (!string.IsNullOrEmpty(block.Info))
        {
            html.Append(" class=\"language-").Append(Escape(block.Info)).Append('"');
        }

        html.Append('>');
        foreach (var token in CodeHighlighter.Highlight(block.Text, block.Info))
        {
            if (token.Kind == CodeTokenKind.Plain)
            {
                html.Append(Escape(token.Text));
            }
            else
            {
                html.Append("<span class=\"tok-").Append(TokenClass(token.Kind)).Append("\">")
                    .Append(Escape(token.Text)).Append("</span>");
            }
        }

        html.Append("</code></pre>\n");
    }

    private const float InlineMathFontSize = 16f;
    private const float BlockMathFontSize = 22f;
    private const string LightMathInk = "#1D232C";
    private const string DarkMathInk = "#F3EFE6";

    private static readonly MermaidPalette LightMermaid = new(
        "#FBFAF7", "#1D232C", "#69645C", "#E3563B", "#69645C", "#F6F2EB", "#E0D9CD");

    private static readonly MermaidPalette DarkMermaid = new(
        "#1C222A", "#F3EFE6", "#ABA49A", "#FF6B4E", "#ABA49A", "#202831", "#43505D");

    private static (MathImage Light, MathImage Dark)? RenderMathPair(
        string source,
        float fontSize,
        bool displayMath)
    {
        if (!MathRenderer.TryRender(source, fontSize, displayMath, LightMathInk, out var light, out _) ||
            light is null)
        {
            return null;
        }

        if (!MathRenderer.TryRender(source, fontSize, displayMath, DarkMathInk, out var dark, out _) ||
            dark is null)
        {
            return null;
        }

        return (light, dark);
    }

    private static string RenderMathInline(InlineRun run, HtmlExportOptions options)
    {
        if (RenderMathPair(run.Text, InlineMathFontSize, run.DisplayMath) is { } pair)
        {
            return "<span class=\"math math-inline\" role=\"math\" aria-label=\"" +
                   EscapeAttribute(run.Text) + "\">" +
                   RenderMathPicture(pair.Light, pair.Dark, displayMath: false) +
                   "</span>";
        }

        var source = run.DisplayMath ? "$$" + run.Text + "$$" : "$" + run.Text + "$";
        return "<code class=\"math-source\">" + Escape(source) + "</code>";
    }

    private static string RenderMathPicture(MathImage light, MathImage dark, bool displayMath)
    {
        var width = Math.Max(1, (int)Math.Round(light.Width, MidpointRounding.AwayFromZero));
        var height = Math.Max(1, (int)Math.Round(light.Height, MidpointRounding.AwayFromZero));
        var alignment = !displayMath && light.Descent > 0
            ? " style=\"vertical-align:-" + Number(light.Descent) + "px\""
            : string.Empty;
        return "<picture>" +
               "<source media=\"(prefers-color-scheme: dark)\" srcset=\"" + dark.DataUri + "\">" +
               "<img src=\"" + light.DataUri + "\" alt=\"\" width=\"" + width + "\" height=\"" + height +
               "\"" + alignment + ">" +
               "</picture>";
    }

    private static void AppendMathBlock(
        StringBuilder html,
        MarkdownBlock block,
        string classes,
        string style,
        HtmlExportOptions options)
    {
        if (RenderMathPair(block.Text, BlockMathFontSize, displayMath: true) is { } pair)
        {
            html.Append("<div class=\"math-block ").Append(classes).Append('"').Append(style)
                .Append(" role=\"math\" aria-label=\"").Append(EscapeAttribute(block.Text)).Append("\">\n")
                .Append(RenderMathPicture(pair.Light, pair.Dark, displayMath: true))
                .Append("\n</div>\n");
            return;
        }

        html.Append("<div class=\"math-block math-error ").Append(classes).Append('"').Append(style).Append(">\n");
        AppendHint(html, HintMathNotRendered(options.Language));
        html.Append("<pre class=\"code math-source\"><code>").Append(Escape(block.Text))
            .Append("</code></pre>\n</div>\n");
    }

    private static void AppendMermaidBlock(
        StringBuilder html,
        MarkdownBlock block,
        string classes,
        string style,
        HtmlExportOptions options)
    {
        var renderedLight = MermaidDiagramRenderer.TryRenderSvg(
            block.Text,
            LightMermaid,
            out var light,
            out var lightError);
        if (renderedLight && light is not null &&
            MermaidDiagramRenderer.TryRenderSvg(block.Text, DarkMermaid, out var dark, out _) &&
            dark is not null)
        {
            var lightUri = "data:image/svg+xml;base64," +
                           Convert.ToBase64String(Encoding.UTF8.GetBytes(light.Source));
            var darkUri = "data:image/svg+xml;base64," +
                          Convert.ToBase64String(Encoding.UTF8.GetBytes(dark.Source));
            var alt = options.Language == "zh-CN" ? "Mermaid 图表" : "Mermaid diagram";
            var width = Math.Max(1, (int)Math.Ceiling(light.Width));
            var height = Math.Max(1, (int)Math.Ceiling(light.Height));
            html.Append("<figure class=\"mermaid-block ").Append(classes).Append('"').Append(style).Append(">\n")
                .Append("<picture><source media=\"(prefers-color-scheme: dark)\" srcset=\"")
                .Append(darkUri)
                .Append("\"><img src=\"").Append(lightUri)
                .Append("\" alt=\"").Append(EscapeAttribute(alt))
                .Append("\" width=\"").Append(width).Append("\" height=\"").Append(height).Append("\"></picture>\n")
                .Append("</figure>\n");
            return;
        }

        html.Append("<div class=\"mermaid-block mermaid-error ").Append(classes).Append('"').Append(style).Append(">\n");
        var hint = HintMermaidNotRendered(options.Language);
        if (!string.IsNullOrWhiteSpace(lightError))
        {
            hint += " " + lightError;
        }

        AppendHint(html, hint);
        html.Append("<pre class=\"code\"><code class=\"language-mermaid\">").Append(Escape(block.Text))
            .Append("</code></pre>\n</div>\n");
    }

    private static string Number(double value) =>
        value.ToString("0.##", CultureInfo.InvariantCulture);

    private static void AppendTable(
        StringBuilder html,
        MarkdownBlock block,
        string classes,
        string style,
        HtmlExportOptions options,
        ImageState images)
    {
        html.Append("<div class=\"table-wrap\"><table class=\"").Append(classes).Append("\"").Append(style).Append(">\n");
        var wroteHeader = false;
        foreach (var row in block.Rows)
        {
            if (row.IsHeader && !wroteHeader)
            {
                html.Append("<thead><tr>");
                foreach (var cell in row.Cells)
                {
                    html.Append("<th style=\"text-align:").Append(Align(cell.Alignment)).Append("\">")
                        .Append(RenderInlines(cell.Inlines, options, images)).Append("</th>");
                }

                html.Append("</tr></thead>\n");
                wroteHeader = true;
                continue;
            }

            html.Append("<tr>");
            foreach (var cell in row.Cells)
            {
                html.Append("<td style=\"text-align:").Append(Align(cell.Alignment)).Append("\">")
                    .Append(RenderInlines(cell.Inlines, options, images)).Append("</td>");
            }

            html.Append("</tr>\n");
        }

        html.Append("</table></div>\n");
        if (block.HasInlineHtml)
        {
            AppendHint(html, HintHtmlNotRendered(options.Language));
        }
    }

    private static void AppendImage(
        StringBuilder html,
        string? url,
        string? alt,
        string? title,
        string? link,
        int width,
        int widthPercent,
        int height,
        TableColumnAlignment alignment,
        string classes,
        string style,
        HtmlExportOptions options,
        ImageState images)
    {
        var altText = alt ?? string.Empty;
        var resolved = images.Resolve(url);
        if (resolved.Kind == ImageKind.Remote)
        {
            AppendPlaceholder(html, classes, style, HintRemoteImage(options.Language), url ?? string.Empty);
            return;
        }

        if (resolved.Kind == ImageKind.Missing)
        {
            AppendPlaceholder(html, classes, style, HintMissingImage(options.Language), url ?? string.Empty);
            return;
        }

        var alignmentClass = alignment switch
        {
            TableColumnAlignment.Center => " image-center",
            TableColumnAlignment.Right => " image-right",
            _ => string.Empty
        };
        html.Append("<figure class=\"").Append(classes).Append(alignmentClass).Append("\"").Append(style).Append('>');
        var safeLink = SafeHref(link);
        if (safeLink is not null)
        {
            html.Append("<a href=\"").Append(EscapeAttribute(safeLink)).Append("\">");
        }

        html.Append("<img src=\"").Append(EscapeAttribute(resolved.Value)).Append("\" alt=\"")
            .Append(EscapeAttribute(altText)).Append('"');
        if (!string.IsNullOrWhiteSpace(title))
        {
            html.Append(" title=\"").Append(EscapeAttribute(title)).Append('"');
        }
        if (width > 0)
        {
            html.Append(" width=\"").Append(width).Append('"');
        }

        if (widthPercent > 0)
        {
            html.Append(" style=\"width:").Append(widthPercent).Append("%\"");
        }

        if (height > 0)
        {
            html.Append(" height=\"").Append(height).Append('"');
        }

        html.Append(" loading=\"lazy\">");
        if (safeLink is not null)
        {
            html.Append("</a>");
        }

        var caption = string.IsNullOrWhiteSpace(title) ? altText : title;
        if (!string.IsNullOrWhiteSpace(caption))
        {
            html.Append("<figcaption>").Append(Escape(caption)).Append("</figcaption>");
        }

        html.Append("</figure>\n");
    }

    private static void AppendPlaceholder(
        StringBuilder html,
        string classes,
        string style,
        string hint,
        string detail)
    {
        html.Append("<div class=\"").Append(classes).Append(" image-placeholder\"").Append(style).Append(">")
            .Append("<div class=\"placeholder-icon\">▧</div>")
            .Append("<div class=\"placeholder-title\">").Append(Escape(hint)).Append("</div>")
            .Append("<div class=\"placeholder-detail\">").Append(Escape(detail)).Append("</div>")
            .Append("</div>\n");
    }

    private static string RenderInlines(
        IReadOnlyList<InlineRun> runs,
        HtmlExportOptions options,
        ImageState images)
    {
        if (runs.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        foreach (var run in runs)
        {
            switch (run.Kind)
            {
                case InlineKind.LineBreak:
                    builder.Append(run.HardBreak ? "<br>" : "\n");
                    continue;

                case InlineKind.Image:
                {
                    var resolved = images.Resolve(run.Url);
                    if (resolved.Kind == ImageKind.Valid)
                    {
                        var image = new StringBuilder("<img class=\"inline-image\" src=\"")
                            .Append(EscapeAttribute(resolved.Value))
                            .Append("\" alt=\"").Append(EscapeAttribute(run.Text)).Append('"');
                        if (!string.IsNullOrWhiteSpace(run.Title))
                        {
                            image.Append(" title=\"").Append(EscapeAttribute(run.Title)).Append('"');
                        }

                        if (run.ImageWidth > 0)
                        {
                            image.Append(" width=\"").Append(run.ImageWidth).Append('"');
                        }

                        if (run.ImageWidthPercent > 0)
                        {
                            image.Append(" style=\"width:").Append(run.ImageWidthPercent).Append("%\"");
                        }

                        if (run.ImageHeight > 0)
                        {
                            image.Append(" height=\"").Append(run.ImageHeight).Append('"');
                        }

                        image.Append('>');
                        var inlineLink = SafeHref(run.LinkUrl);
                        if (inlineLink is not null)
                        {
                            builder.Append("<a href=\"").Append(EscapeAttribute(inlineLink)).Append("\">")
                                .Append(image).Append("</a>");
                        }
                        else
                        {
                            builder.Append(image);
                        }
                    }
                    else
                    {
                        builder.Append("<span class=\"inline-image-missing\">")
                            .Append(Escape(string.IsNullOrWhiteSpace(run.Text) ? "image" : run.Text))
                            .Append("</span>");
                    }

                    continue;
                }

                case InlineKind.Math:
                    builder.Append(RenderMathInline(run, options));
                    continue;

                case InlineKind.TaskCheckbox:
                    builder.Append("<input type=\"checkbox\" disabled class=\"task\"")
                        .Append(run.Checked ? " checked" : string.Empty).Append('>');
                    continue;

                case InlineKind.FootnoteRef:
                    builder.Append("<sup class=\"footnote-ref\"");
                    if (images.MarkFootnoteReference(run.Text))
                    {
                        builder.Append(" id=\"fnref").Append(EscapeAttribute(run.Text)).Append('"');
                    }

                    builder.Append("><a href=\"#fn").Append(EscapeAttribute(run.Text)).Append("\">")
                        .Append(Escape(run.Text)).Append("</a></sup>");
                    continue;
            }

            if (run.Kind == InlineKind.Html && IsLineBreakTag(run.Text))
            {
                builder.Append("<br>");
                continue;
            }

            var text = Escape(run.Text);
            if (run.Kind == InlineKind.Code)
            {
                text = "<code>" + text + "</code>";
            }

            if (run.Marked)
            {
                text = "<mark>" + text + "</mark>";
            }

            if (run.Inserted)
            {
                text = "<ins>" + text + "</ins>";
            }

            if (run.Superscript)
            {
                text = "<sup>" + text + "</sup>";
            }

            if (run.Subscript)
            {
                text = "<sub>" + text + "</sub>";
            }

            if (run.Abbreviation)
            {
                text = string.IsNullOrWhiteSpace(run.Title)
                    ? "<abbr>" + text + "</abbr>"
                    : "<abbr title=\"" + EscapeAttribute(run.Title) + "\">" + text + "</abbr>";
            }

            if (run.Keyboard)
            {
                text = "<kbd>" + text + "</kbd>";
            }

            if (run.Underline)
            {
                text = "<u>" + text + "</u>";
            }

            if (run.Bold)
            {
                text = "<strong>" + text + "</strong>";
            }

            if (run.Italic)
            {
                text = "<em>" + text + "</em>";
            }

            if (run.Strikethrough)
            {
                text = "<del>" + text + "</del>";
            }

            if (!string.IsNullOrWhiteSpace(run.Url))
            {
                var safe = SafeHref(run.Url);
                if (safe is not null)
                {
                    text = "<a href=\"" + EscapeAttribute(safe) + "\""
                        + (string.IsNullOrWhiteSpace(run.Title)
                            ? string.Empty
                            : " title=\"" + EscapeAttribute(run.Title) + "\"")
                        + ">" + text + "</a>";
                }
            }

            builder.Append(text);
        }

        return builder.ToString();
    }

    private static bool IsLineBreakTag(string tag) =>
        tag.Trim().ToLowerInvariant() is "<br>" or "<br/>" or "<br />";

    private static string ComposeHtml(string title, string language, string body) =>
        $$"""
        <!doctype html>
        <html lang="{{EscapeAttribute(language)}}">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="generator" content="AirMarkdown">
        <title>{{Escape(title)}}</title>
        <style>
        {{Css}}
        </style>
        </head>
        <body>
        <main>
        {{body}}
        </main>
        </body>
        </html>
        """;

    private const string Css = """
        :root {
          color-scheme: light dark;
          --paper: #F1EEE7;
          --paper-deep: #EAE5DC;
          --surface: #FBFAF7;
          --surface-alt: #F6F2EB;
          --border: #E0D9CD;
          --border-strong: #C7BEB0;
          --ink: #1D232C;
          --ink-secondary: #69645C;
          --ink-tertiary: #9A9286;
          --coral: #E3563B;
          --teal: #2E6F63;
          --caution: #B26B1F;
          --danger: #B23A2B;
        }
        @media (prefers-color-scheme: dark) {
          :root {
            --paper: #13171C;
            --paper-deep: #0F1318;
            --surface: #1C222A;
            --surface-alt: #202831;
            --border: #2C343E;
            --border-strong: #43505D;
            --ink: #F3EFE6;
            --ink-secondary: #ABA49A;
            --ink-tertiary: #7B756D;
            --coral: #FF6B4E;
            --teal: #69B3A4;
            --caution: #D9A35A;
            --danger: #FF8E79;
          }
        }
        * { box-sizing: border-box; }
        html { background: var(--paper); }
        body {
          margin: 0;
          padding: 48px 24px 96px;
          background: var(--paper-deep);
          color: var(--ink);
          font-family: Inter, -apple-system, BlinkMacSystemFont, "Segoe UI", "Microsoft YaHei UI", "PingFang SC", "Noto Sans CJK SC", sans-serif;
          font-size: 16px;
          line-height: 1.75;
          -webkit-font-smoothing: antialiased;
        }
        main { max-width: 72ch; margin: 0 auto; }
        h1, h2, h3, h4, h5, h6 {
          margin: 1.6em 0 0.6em;
          line-height: 1.15;
          letter-spacing: -0.03em;
          font-weight: 700;
        }
        h1 { font-size: 2.05em; margin-top: 0.6em; }
        h2 { font-size: 1.55em; }
        h3 { font-size: 1.28em; }
        h4 { font-size: 1.1em; }
        h5, h6 { font-size: 1em; color: var(--ink-secondary); }
        p { margin: 0.9em 0; }
        a { color: var(--coral); text-decoration-thickness: 0.08em; text-underline-offset: 0.18em; }
        strong { font-weight: 650; }
        del { color: var(--ink-secondary); }
        code, pre {
          font-family: "JetBrains Mono", "Cascadia Mono", Consolas, "DejaVu Sans Mono", monospace;
          font-variant-ligatures: none;
        }
        :not(pre) > code {
          font-size: 0.88em;
          padding: 0.12em 0.34em;
          border-radius: 4px;
          background: var(--surface-alt);
          color: var(--teal);
        }
        pre.code {
          margin: 1.2em 0;
          padding: 16px 18px;
          background: var(--surface);
          border: 1px solid var(--border);
          border-radius: 12px;
          overflow-x: auto;
          font-size: 13px;
          line-height: 1.6;
        }
        pre.code code { color: var(--ink); }
        .math-inline { white-space: nowrap; }
        .math-inline picture { display: inline; }
        .math-inline img { max-width: 100%; }
        .math-block { margin: 1.15em 0; text-align: center; }
        .math-block picture { display: block; }
        .math-block img { display: inline-block; max-width: 100%; height: auto; }
        .math-error { text-align: left; }
        pre.math-source { white-space: pre-wrap; overflow-wrap: anywhere; }
        .mermaid-block { margin: 1.2em 0; }
        .mermaid-block picture { display: block; }
        .mermaid-block img { display: block; max-width: 100%; height: auto; margin: 0 auto; }
        pre.raw-html {
          white-space: pre-wrap;
          margin: 1.2em 0;
          padding: 14px 16px;
          background: var(--surface-alt);
          border-left: 2px solid var(--border-strong);
          border-radius: 6px;
          color: var(--ink-secondary);
          font-size: 13px;
        }
        .tok-keyword, .tok-tag { color: var(--coral); }
        .tok-string { color: var(--teal); }
        .tok-number { color: var(--caution); }
        .tok-comment { color: var(--ink-tertiary); font-style: italic; }
        .tok-attribute { color: var(--caution); }
        .tok-operator, .tok-punctuation { color: var(--ink-secondary); }
        .tok-function { color: var(--ink); font-weight: 600; }
        .tok-heading { color: var(--ink); font-weight: 700; }
        .tok-emphasis { color: var(--ink-secondary); }
        .tok-link { color: var(--coral); }
        .tok-code { color: var(--teal); }
        blockquote, .quote {
          margin: 0.9em 0;
          padding: 0.1em 0 0.1em 1em;
          border-left: 2px solid var(--border-strong);
          color: var(--ink-secondary);
        }
        .quote.q2 { margin-left: 1em; }
        .quote.q3 { margin-left: 2em; }
        .quote.q4 { margin-left: 3em; }
        .quote.q5 { margin-left: 4em; }
        .quote.q6 { margin-left: 5em; }
        ul, ol { margin: 0.9em 0; padding-left: 1.5em; }
        li { margin: 0.28em 0; }
        li > p { margin: 0.25em 0; }
        ul ul, ul ol, ol ul, ol ol { margin: 0.15em 0; }
        mark { background: rgba(217, 163, 90, 0.35); color: inherit; padding: 0 0.12em; border-radius: 3px; }
        ins { text-decoration: underline; text-underline-offset: 0.15em; }
        sup, sub { font-size: 0.75em; line-height: 0; }
        .footnote-back { margin-left: 0.45em; text-decoration: none; }
        .image-center { text-align: center; }
        .image-right { text-align: right; }
        .image-center img, .image-right img { display: block; }
        .image-center img { margin: 0 auto; }
        .image-right img { margin-left: auto; }
        dd > p, dd > ul, dd > ol, dd > pre { margin: 0.35em 0; }
        .task { accent-color: var(--coral); margin: 0 0.45em 0 0; }
        hr {
          border: 0;
          border-top: 1px solid var(--border);
          margin: 1.9em 0;
        }
        .table-wrap { overflow-x: auto; margin: 1.2em 0; }
        table { border-collapse: collapse; min-width: 50%; font-size: 0.95em; }
        th, td {
          border: 1px solid var(--border);
          padding: 0.42em 0.7em;
          vertical-align: top;
        }
        th { background: var(--surface-alt); font-weight: 650; }
        figure { margin: 1.2em 0; }
        figure img, img.inline-image {
          max-width: 100%;
          height: auto;
          border-radius: 8px;
          border: 1px solid var(--border);
        }
        figcaption { color: var(--ink-tertiary); font-size: 13px; margin-top: 0.45em; }
        .image-placeholder {
          display: flex;
          flex-direction: column;
          align-items: center;
          gap: 0.25em;
          margin: 1.2em 0;
          padding: 28px 20px;
          background: var(--surface-alt);
          border: 1px dashed var(--border-strong);
          border-radius: 12px;
          color: var(--ink-secondary);
        }
        .placeholder-icon { font-size: 22px; color: var(--ink-tertiary); }
        .placeholder-title { font-size: 13px; font-weight: 600; }
        .placeholder-detail { font-size: 12px; color: var(--ink-tertiary); word-break: break-all; }
        .hint {
          margin: 0.5em 0 0;
          color: var(--ink-tertiary);
          font-size: 12.5px;
        }
        .inline-image-missing { color: var(--ink-tertiary); font-style: italic; }
        .alert {
          margin: 1.1em 0;
          padding: 10px 16px;
          background: var(--surface-alt);
          border-left: 3px solid var(--teal);
          border-radius: 0 8px 8px 0;
        }
        .alert-label {
          margin: 0 0 0.35em;
          font-size: 11px;
          font-weight: 700;
          letter-spacing: 0.09em;
          color: var(--teal);
        }
        .alert-warning { border-left-color: var(--caution); }
        .alert-warning .alert-label { color: var(--caution); }
        .alert-important, .alert-caution { border-left-color: var(--coral); }
        .alert-important .alert-label, .alert-caution .alert-label { color: var(--coral); }
        dl.definition-list { margin: 1.1em 0; }
        dl.definition-list dt { font-weight: 650; margin-top: 0.6em; }
        dl.definition-list dd { margin: 0.15em 0 0.5em 1.6em; color: var(--ink-secondary); }
        .footnotes {
          margin-top: 2.4em;
          padding-top: 0.9em;
          border-top: 1px solid var(--border);
          font-size: 0.92em;
          color: var(--ink-secondary);
        }
        .footnotes h2 {
          font-size: 0.75em;
          letter-spacing: 0.1em;
          text-transform: uppercase;
          color: var(--ink-tertiary);
          margin: 0 0 0.6em;
        }
        .footnotes ol { padding-left: 1.4em; }
        .footnotes li { margin: 0.3em 0; }
        .footnote-number { color: var(--ink-tertiary); }
        .footnote-ref a { text-decoration: none; font-size: 0.78em; }
        """;

    private static string TokenClass(CodeTokenKind kind) => kind switch
    {
        CodeTokenKind.Keyword => "keyword",
        CodeTokenKind.String => "string",
        CodeTokenKind.Number => "number",
        CodeTokenKind.Comment => "comment",
        CodeTokenKind.Tag => "tag",
        CodeTokenKind.Attribute => "attribute",
        CodeTokenKind.Operator => "operator",
        CodeTokenKind.Punctuation => "punctuation",
        CodeTokenKind.Function => "function",
        CodeTokenKind.Heading => "heading",
        CodeTokenKind.Emphasis => "emphasis",
        CodeTokenKind.Link => "link",
        CodeTokenKind.Code => "code",
        _ => "plain"
    };

    private static string Align(TableColumnAlignment alignment) => alignment switch
    {
        TableColumnAlignment.Left => "left",
        TableColumnAlignment.Center => "center",
        TableColumnAlignment.Right => "right",
        _ => "left"
    };

    private static void AppendHint(StringBuilder html, string hint) =>
        html.Append("<p class=\"hint\">").Append(Escape(hint)).Append("</p>\n");

    private static string HintHtmlNotRendered(string language) =>
        language == "zh-CN" ? "内联 HTML 未渲染，按文本显示。" : "Inline HTML is shown as text, not rendered.";

    private static string HintMathNotRendered(string language) =>
        language == "zh-CN"
            ? "数学公式无法渲染，显示 TeX 源码。"
            : "Could not render this formula; showing its TeX source.";

    private static string HintMermaidNotRendered(string language) =>
        language == "zh-CN"
            ? "Mermaid 图表无法渲染，显示图表源码。"
            : "Could not render this Mermaid diagram; showing its source.";

    private static string HintRemoteImage(string language) =>
        language == "zh-CN" ? "远程图片不加载" : "Remote images are not loaded";

    private static string HintMissingImage(string language) =>
        language == "zh-CN" ? "找不到图片" : "Image not found";

    private static string? SafeHref(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        var value = url.Trim();
        if (value.StartsWith('#') || value.StartsWith('/'))
        {
            return value;
        }

        if (value.StartsWith("./", StringComparison.Ordinal) ||
            value.StartsWith("../", StringComparison.Ordinal))
        {
            return value;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
        {
            return value;
        }

        return uri.Scheme switch
        {
            "http" or "https" or "mailto" => value,
            _ => null
        };
    }

    private static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace("&", "&amp;", StringComparison.Ordinal)
            .Replace("<", "&lt;", StringComparison.Ordinal)
            .Replace(">", "&gt;", StringComparison.Ordinal)
            .Replace("\"", "&quot;", StringComparison.Ordinal)
            .Replace("'", "&#39;", StringComparison.Ordinal);
    }

    private static string EscapeAttribute(string? value) => Escape(value);

    private enum ImageKind
    {
        Valid,
        Missing,
        Remote
    }

    private readonly record struct ResolvedImage(ImageKind Kind, string Value);

    private sealed class ImageState
    {
        private readonly HtmlExportOptions _options;
        private readonly Dictionary<string, ResolvedImage> _cache = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<int> _footnoteRefs = [];
        private long _embeddedBytes;

        public ImageState(HtmlExportOptions options) => _options = options;

        /// <summary>True the first time a footnote reference is written, so only one gets an id.</summary>
        public bool MarkFootnoteReference(string? number)
        {
            return int.TryParse(number, out var value) && _footnoteRefs.Add(value);
        }

        public bool HasFootnoteReference(int number) => _footnoteRefs.Contains(number);

        public int EmbeddedCount { get; private set; }

        public int LinkedCount { get; private set; }

        public int PlaceholderCount { get; private set; }

        public bool FellBackToRelative { get; private set; }

        public ResolvedImage Resolve(string? url)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                PlaceholderCount++;
                return new ResolvedImage(ImageKind.Missing, string.Empty);
            }

            if (_cache.TryGetValue(url, out var cached))
            {
                return cached;
            }

            var resolved = ResolveCore(url);
            _cache[url] = resolved;
            return resolved;
        }

        private ResolvedImage ResolveCore(string url)
        {
            var mirrored = LocalImageMirror.TryResolve(url, _options.DocumentDirectory);
            if (mirrored is not null)
            {
                return ResolveFile(mirrored);
            }

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("//", StringComparison.Ordinal))
            {
                PlaceholderCount++;
                return new ResolvedImage(ImageKind.Remote, url);
            }

            if (url.Contains("://", StringComparison.Ordinal) &&
                !url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                PlaceholderCount++;
                return new ResolvedImage(ImageKind.Remote, url);
            }

            string? path = null;
            try
            {
                if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                {
                    if (Uri.TryCreate(url, UriKind.Absolute, out var fileUri) && fileUri.IsFile)
                    {
                        path = fileUri.LocalPath;
                    }
                }
                else
                {
                    var decoded = Uri.UnescapeDataString(url.Replace('\\', '/'));
                    path = Path.IsPathRooted(decoded)
                        ? Path.GetFullPath(decoded)
                        : Path.GetFullPath(Path.Combine(_options.DocumentDirectory, decoded));
                }
            }
            catch
            {
                PlaceholderCount++;
                return new ResolvedImage(ImageKind.Missing, url);
            }

            if (path is null || !File.Exists(path))
            {
                PlaceholderCount++;
                return new ResolvedImage(ImageKind.Missing, url);
            }

            return ResolveFile(path);
        }

        private ResolvedImage ResolveFile(string path)
        {
            var length = new FileInfo(path).Length;
            if (_options.MaxEmbeddedImageBytes > 0 && _embeddedBytes + length <= _options.MaxEmbeddedImageBytes)
            {
                try
                {
                    var bytes = File.ReadAllBytes(path);
                    _embeddedBytes += bytes.Length;
                    EmbeddedCount++;
                    return new ResolvedImage(ImageKind.Valid, "data:" + MimeType(path) + ";base64," + Convert.ToBase64String(bytes));
                }
                catch
                {
                    // Fall through to a relative reference.
                }
            }

            FellBackToRelative = true;
            LinkedCount++;
            var relative = Path.GetRelativePath(_options.OutputDirectory, path).Replace('\\', '/');
            return new ResolvedImage(ImageKind.Valid, relative);
        }

        private static string MimeType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".svg" => "image/svg+xml",
            ".bmp" => "image/bmp",
            ".avif" => "image/avif",
            _ => "application/octet-stream"
        };
    }
}
