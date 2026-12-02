using AirMarkdown.Core.Documents;

namespace AirMarkdown.Core.Tests;

/// <summary>
/// Covers the 0.3 additions: YAML front matter, footnotes, definition lists, GitHub alerts,
/// heading anchors and dropped HTML comments.
/// </summary>
public sealed class MarkdownExtensionsTests
{
    private static BlockDocument Parse(string text) => new MarkdownParser().Parse(text);

    [Fact]
    public void FrontMatterBecomesItsOwnBlock()
    {
        var document = Parse("---\ntitle: Test\ntags: [a, b]\n---\n\n# Body\n");

        var frontMatter = Assert.Single(document.Blocks, block => block.Kind == BlockKind.FrontMatter);
        Assert.Contains("title: Test", frontMatter.Text);
        Assert.Equal(BlockKind.Heading, document.Blocks[^1].Kind);
    }

    [Fact]
    public void FootnotesBecomeDefinitionsAndReferences()
    {
        var document = Parse("Text[^a] and more[^b].\n\n[^a]: note a\n[^b]: note b\n");

        var refs = document.Blocks
            .SelectMany(block => block.Inlines)
            .Where(run => run.Kind == InlineKind.FootnoteRef)
            .ToArray();
        Assert.Equal(2, refs.Length);
        Assert.Equal("#fn1", refs[0].Url);
        Assert.Equal("#fn2", refs[1].Url);

        var definitions = document.Blocks.Where(block => block.Kind == BlockKind.FootnoteDefinition).ToArray();
        Assert.Equal(2, definitions.Length);
        Assert.Equal(1, definitions[0].FootnoteNumber);
        Assert.Equal(2, definitions[1].FootnoteNumber);
        Assert.True(definitions[0].FootnoteStart);
        Assert.False(definitions[1].FootnoteStart);
        Assert.Equal("note a", string.Concat(definitions[0].Inlines.Select(run => run.Text)));
    }

    [Fact]
    public void DefinitionListFlattensToTermAndItems()
    {
        var document = Parse("Term\n: first definition\n: second definition\n");

        Assert.Equal(
            [BlockKind.DefinitionTerm, BlockKind.DefinitionItem, BlockKind.DefinitionItem],
            document.Blocks.Select(block => block.Kind));
        Assert.Equal("Term", string.Concat(document.Blocks[0].Inlines.Select(run => run.Text)));
        Assert.Equal("second definition", string.Concat(document.Blocks[2].Inlines.Select(run => run.Text)));
    }

    [Fact]
    public void GitHubAlertMarksEveryBlock()
    {
        var document = Parse("> [!WARNING]\n> first\n>\n> second\n");

        Assert.All(document.Blocks, block => Assert.Equal(AlertKind.Warning, block.Alert));
        Assert.True(document.Blocks[0].AlertStart);
        Assert.False(document.Blocks[1].AlertStart);
        Assert.True(document.Blocks[^1].AlertEnd);
        Assert.DoesNotContain(document.Blocks.SelectMany(block => block.Inlines), run => run.Text.Contains("[!WARNING]"));
    }

    [Fact]
    public void HeadingAnchorsAreUnique()
    {
        var document = Parse("# Hello, World!\n\n## Hello World\n\n## Hello World\n\n# 中文 标题\n");

        Assert.Equal(
            ["hello-world", "hello-world-2", "hello-world-3", "中文-标题"],
            document.Blocks.Where(block => block.Kind == BlockKind.Heading).Select(block => block.Anchor));
        Assert.Equal(
            ["hello-world", "hello-world-2", "hello-world-3", "中文-标题"],
            document.Outline.Select(item => item.Anchor));
    }

    [Fact]
    public void HtmlCommentsAreDropped()
    {
        var document = Parse("<!-- hidden -->\n\nText <!-- inline --> here\n");

        var paragraph = Assert.Single(document.Blocks);
        Assert.Equal(BlockKind.Paragraph, paragraph.Kind);
        Assert.DoesNotContain(paragraph.Inlines, run => run.Kind == InlineKind.Html);
        Assert.DoesNotContain(document.Blocks, block => block.Kind == BlockKind.HtmlBlock);
    }

    [Fact]
    public void EmphasisExtrasSetInlineFlags()
    {
        var document = Parse("==mark== ^sup^ ~sub~ ++ins++\n");
        var runs = Assert.Single(document.Blocks).Inlines;

        Assert.Contains(runs, run => run.Text == "mark" && run.Marked);
        Assert.Contains(runs, run => run.Text == "sup" && run.Superscript);
        Assert.Contains(runs, run => run.Text == "sub" && run.Subscript);
        Assert.Contains(runs, run => run.Text == "ins" && run.Inserted);
        Assert.DoesNotContain(runs, run => run.Text.Contains("==", StringComparison.Ordinal));
    }

    [Fact]
    public void EmojiShortcodesBecomeText()
    {
        var document = Parse(":smile: :rocket:\n");
        var text = string.Concat(Assert.Single(document.Blocks).Inlines.Select(run => run.Text));

        Assert.Contains("😄", text);
        Assert.Contains("🚀", text);
        Assert.DoesNotContain(":smile:", text);
    }

    [Fact]
    public void ImageAttributesAreAttachedAndRemovedFromText()
    {
        var document = Parse("![alt](pixel.png){width=120 height=80 align=center}\n");
        var image = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Image, image.Kind);
        Assert.Equal(120, image.ImageWidth);
        Assert.Equal(80, image.ImageHeight);
        Assert.Equal(TableColumnAlignment.Center, image.ImageAlignment);
        Assert.DoesNotContain("{width", string.Concat(image.Inlines.Select(run => run.Text)));
    }

    [Fact]
    public void InlineImageAttributesStayOnTheInlineRun()
    {
        var document = Parse("before ![alt](pixel.png){width=240} after\n");
        var runs = Assert.Single(document.Blocks).Inlines;

        var image = Assert.Single(runs, run => run.Kind == InlineKind.Image);
        Assert.Equal(240, image.ImageWidth);
        Assert.DoesNotContain(runs, run => run.Text.Contains("{width", StringComparison.Ordinal));
    }

    [Fact]
    public void InlineHtmlSubsetBecomesRunStyles()
    {
        var document = Parse(
            "Press <kbd>Ctrl</kbd> and <mark>this</mark>, H<sub>2</sub>O, x<sup>2</sup>, <u>under</u>, <s>gone</s>.\n");
        var block = Assert.Single(document.Blocks);

        Assert.DoesNotContain(block.Inlines, run => run.Kind == InlineKind.Html);
        Assert.False(block.HasInlineHtml);
        Assert.Contains(block.Inlines, run => run.Keyboard && run.Text == "Ctrl");
        Assert.Contains(block.Inlines, run => run.Marked && run.Text == "this");
        Assert.Contains(block.Inlines, run => run.Subscript && run.Text == "2");
        Assert.Contains(block.Inlines, run => run.Superscript && run.Text == "2");
        Assert.Contains(block.Inlines, run => run.Underline && run.Text == "under");
        Assert.Contains(block.Inlines, run => run.Strikethrough && run.Text == "gone");
    }

    [Fact]
    public void UnknownInlineHtmlStillWarns()
    {
        var block = Assert.Single(Parse("before <span>raw</span> after\n").Blocks);

        Assert.True(block.HasInlineHtml);
        Assert.Contains(block.Inlines, run => run.Kind == InlineKind.Html && run.Text.Contains("span"));
    }

    [Fact]
    public void ImageTitleBecomesCaption()
    {
        var document = Parse("![alt](pixel.png \"A visible caption\")\n");
        var image = Assert.Single(document.Blocks);

        Assert.Equal("alt", image.ImageAlt);
        Assert.Equal("A visible caption", image.ImageTitle);
    }

    [Fact]
    public void ImageWidthPercentIsParsed()
    {
        var document = Parse("![alt](pixel.png){width=50%}\n");
        var image = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Image, image.Kind);
        Assert.Equal(50, image.ImageWidthPercent);
        Assert.Equal(0, image.ImageWidth);
    }

    [Fact]
    public void LinkedImageKeepsOuterLink()
    {
        var document = Parse("[![alt](pixel.png)](https://example.com)\n");
        var image = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Image, image.Kind);
        Assert.Equal("pixel.png", image.ImageUrl);
        Assert.Equal("https://example.com", image.ImageLink);
    }

    [Fact]
    public void CitationTextSurvives()
    {
        var block = Assert.Single(Parse("A \"\"citation\"\" here\n").Blocks);
        var text = string.Concat(block.Inlines.Select(run => run.Text));

        Assert.Contains("citation", text);
    }

    [Fact]
    public void FigureKeepsImageAndCaption()
    {
        var blocks = Parse("^^^\n![alt](image.png)\n^^^ A caption\n").Blocks;

        var image = Assert.Single(blocks);
        Assert.Equal(BlockKind.Image, image.Kind);
        Assert.Equal("A caption", image.ImageTitle);
    }

    [Fact]
    public void AbbreviationsKeepExpansion()
    {
        var document = Parse("*[HTML]: Hyper Text Markup Language\n\nHTML text\n");
        var paragraph = document.Blocks.Last();

        var run = Assert.Single(paragraph.Inlines, run => run.Abbreviation);
        Assert.Equal("HTML", run.Text);
        Assert.Equal("Hyper Text Markup Language", run.Title);
    }

    [Fact]
    public void SmartyPantsConvertsQuotesAndDashes()
    {
        var block = Assert.Single(Parse("\"Hello\" -- world...\n").Blocks);
        var text = string.Concat(block.Inlines.Select(run => run.Text));

        Assert.Contains("“Hello”", text);
        Assert.Contains("–", text);
        Assert.Contains("…", text);
    }

    [Fact]
    public void HeadingGenericAttributesSetAnchorAndClasses()
    {
        var document = Parse("## Custom title {#my-id .wide .accent}\n");
        var heading = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Heading, heading.Kind);
        Assert.Equal("my-id", heading.Anchor);
        Assert.Equal(["wide", "accent"], heading.CssClasses);
        Assert.DoesNotContain("{#my-id", heading.HeadingText);
    }

    [Fact]
    public void GridTablesParseAsTables()
    {
        const string source = """
            +-------+-------+
            | A     | B     |
            +=======+=======+
            | one   | two   |
            | three | four  |
            +-------+-------+
            """;
        var table = Assert.Single(Parse(source + "\n").Blocks);

        Assert.Equal(BlockKind.Table, table.Kind);
        Assert.Equal(2, table.Rows.Count);
        Assert.Equal("A", table.Rows[0].Cells[0].Text);
        Assert.Contains("one", table.Rows[1].Cells[0].Text);
        Assert.Contains("three", table.Rows[1].Cells[0].Text);
        Assert.Contains("four", table.Rows[1].Cells[1].Text);
    }

    [Fact]
    public void FrontMatterSpanCoversDelimiters()
    {
        const string source = "---\ntitle: A\n---\n\n# H\n";
        var document = Parse(source);
        var frontMatter = document.Blocks[0];

        Assert.Equal(BlockKind.FrontMatter, frontMatter.Kind);
        Assert.Equal("---\ntitle: A\n---", source.Substring(frontMatter.Start, frontMatter.Length));
    }

    [Fact]
    public void FootnoteKeepsNestedList()
    {
        var document = Parse("Text[^1]\n\n[^1]: before\n\n    - one\n    - two\n");

        var definition = Assert.Single(document.Blocks, block => block.Kind == BlockKind.FootnoteDefinition);
        Assert.Equal(1, definition.FootnoteNumber);

        var items = document.Blocks.Where(block => block.FootnoteContinuation).ToArray();
        Assert.Equal(2, items.Length);
        Assert.All(items, block => Assert.Equal(1, block.FootnoteNumber));
        Assert.Equal("one", string.Concat(items[0].Inlines.Select(run => run.Text)));
    }

    [Fact]
    public void DefinitionKeepsNestedList()
    {
        var document = Parse("Term\n: definition\n\n    - nested item\n");

        var item = Assert.Single(document.Blocks, block => block.Kind == BlockKind.DefinitionItem);
        Assert.Equal("definition", string.Concat(item.Inlines.Select(run => run.Text)));
        Assert.Contains(document.Blocks, block => block.DefinitionContinuation && block.Kind == BlockKind.ListItem);
    }

    [Fact]
    public void AlertWithNestedQuoteHasNoEmptyBlocksOrSecondLabel()
    {
        var document = Parse("> [!NOTE]\n> > nested quote\n");

        var paragraph = Assert.Single(document.Blocks);
        Assert.Equal(AlertKind.Note, paragraph.Alert);
        Assert.True(paragraph.AlertStart);
        Assert.DoesNotContain(document.Blocks, block => block.Inlines.Count == 0);
    }
}
