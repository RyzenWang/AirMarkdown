using AirMarkdown.Core.Documents;

namespace AirMarkdown.Core.Tests;

public sealed class MarkdownParserTests
{
    private static BlockDocument Parse(string text) => new MarkdownParser().Parse(text);

    [Fact]
    public void HeadingsKeepLevelTextAndSourceSpan()
    {
        var document = Parse("# Hi\n\nSetext\n------\n\n### Three\n");

        Assert.Equal(3, document.Blocks.Count);
        Assert.Equal(BlockKind.Heading, document.Blocks[0].Kind);
        Assert.Equal(1, document.Blocks[0].Level);
        Assert.Equal("Hi", document.Blocks[0].HeadingText);
        Assert.Equal(0, document.Blocks[0].Start);
        Assert.Equal(4, document.Blocks[0].Length);
        Assert.Equal(2, document.Blocks[1].Level);
        Assert.Equal(3, document.Blocks[2].Level);
        Assert.Equal(3, document.Outline.Count);
    }

    [Fact]
    public void EmphasisIsFlattenedOntoRuns()
    {
        var document = Parse("text **bold** *italic* ~~gone~~ `code`\n");
        var paragraph = Assert.Single(document.Blocks);

        Assert.Contains(paragraph.Inlines, run => run.Text == "bold" && run.Bold);
        Assert.Contains(paragraph.Inlines, run => run.Text == "italic" && run.Italic);
        Assert.Contains(paragraph.Inlines, run => run.Text == "gone" && run.Strikethrough);
        Assert.Contains(paragraph.Inlines, run => run.Text == "code" && run.Kind == InlineKind.Code);
    }

    [Fact]
    public void LinksAndImagesAreDistinguished()
    {
        var document = Parse("[site](https://example.com)\n\n![alt](images/a.png)\n");

        Assert.Equal("site", document.Blocks[0].Inlines[0].Text);
        Assert.Equal("https://example.com", document.Blocks[0].Inlines[0].Url);
        Assert.Equal(BlockKind.Image, document.Blocks[1].Kind);
        Assert.Equal("images/a.png", document.Blocks[1].ImageUrl);
        Assert.Equal("alt", document.Blocks[1].ImageAlt);
    }

    [Fact]
    public void TaskListItemsCarryStateAndHideTheCheckboxRun()
    {
        var document = Parse("- [x] done\n- [ ] todo\n");

        Assert.Equal(2, document.Blocks.Count);
        Assert.True(document.Blocks[0].IsTask);
        Assert.True(document.Blocks[0].TaskChecked);
        Assert.False(document.Blocks[1].TaskChecked);
        Assert.DoesNotContain(document.Blocks[0].Inlines, run => run.Kind == InlineKind.TaskCheckbox);
        Assert.Equal("done", string.Concat(document.Blocks[0].Inlines.Select(run => run.Text)).Trim());
    }

    [Fact]
    public void NestedListsGrowTheirDepth()
    {
        var document = Parse("- one\n  - two\n    - three\n- four\n");

        var items = document.Blocks.Where(block => block.Kind == BlockKind.ListItem).ToArray();
        Assert.Equal(4, items.Length);
        Assert.Equal([1, 2, 3, 1], items.Select(item => item.ListDepth).ToArray());
        Assert.Equal(new[] { "•", "•", "•", "•" }, items.Select(item => item.Marker!).ToArray());
    }

    [Fact]
    public void OrderedListMarkersUseTheStartNumber()
    {
        var document = Parse("3. three\n4. four\n");

        Assert.Equal(new[] { "3.", "4." }, document.Blocks.Select(block => block.Marker!).ToArray());
        Assert.All(document.Blocks, block => Assert.True(block.IsOrdered));
    }

    [Fact]
    public void TablesRecordHeaderCellsAndAlignment()
    {
        var document = Parse("| left | center | right |\n|:--|:--:|--:|\n| a | b | c |\n");

        var table = Assert.Single(document.Blocks);
        Assert.Equal(BlockKind.Table, table.Kind);
        Assert.Equal(2, table.Rows.Count);
        Assert.True(table.Rows[0].IsHeader);
        Assert.Equal(TableColumnAlignment.Left, table.Rows[0].Cells[0].Alignment);
        Assert.Equal(TableColumnAlignment.Center, table.Rows[0].Cells[1].Alignment);
        Assert.Equal(TableColumnAlignment.Right, table.Rows[0].Cells[2].Alignment);
        Assert.Equal("b", table.Rows[1].Cells[1].Text);
    }

    [Fact]
    public void FencedCodeKeepsLanguageAndText()
    {
        var document = Parse("```csharp\nvar x = 1;\n```\n");
        var code = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.CodeBlock, code.Kind);
        Assert.Equal("csharp", code.Info);
        Assert.Equal("var x = 1;", code.Text);
    }

    [Fact]
    public void InlineHtmlIsShownAsTextAndFlagged()
    {
        var document = Parse("Hello <span class=\"x\">world</span>.\n");
        var paragraph = Assert.Single(document.Blocks);

        Assert.True(paragraph.HasInlineHtml);
        Assert.Contains(paragraph.Inlines, run => run.Kind == InlineKind.Html && run.Text.Contains("span"));
        Assert.True(document.HasInlineHtml);
    }

    [Fact]
    public void HtmlBlockIsKeptAsRawText()
    {
        var document = Parse("<div>\nraw\n</div>\n");
        var block = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.HtmlBlock, block.Kind);
        Assert.Contains("raw", block.Text);
    }

    [Fact]
    public void QuotesIncreaseDepthForContainedBlocks()
    {
        var document = Parse("> quoted\n>\n> > nested\n");

        Assert.Equal(2, document.Blocks.Count);
        Assert.Equal(1, document.Blocks[0].QuoteDepth);
        Assert.Equal(2, document.Blocks[1].QuoteDepth);
        Assert.Equal("quoted", string.Concat(document.Blocks[0].Inlines.Select(run => run.Text)).Trim());
    }

    [Fact]
    public void ParseReturnsSpansThatPointIntoTheSource()
    {
        const string source = "# one\n\ntwo\n\n```js\nthree();\n```\n";
        var document = Parse(source);

        foreach (var block in document.Blocks)
        {
            Assert.InRange(block.Start, 0, source.Length);
            Assert.InRange(block.Start + block.Length, 0, source.Length);
        }

        Assert.Equal("two", string.Concat(document.Blocks[1].Inlines.Select(run => run.Text)).Trim());
    }

    [Fact]
    public void BlockDiffReusesUnchangedParagraphs()
    {
        var parser = new MarkdownParser();
        var before = parser.Parse("a\n\nb\n\nc\n");
        var after = parser.Parse("a\n\nB\n\nc\n");

        var patch = BlockDiff.Compute(before, after);

        Assert.Equal(1, patch.PrefixCount);
        Assert.Equal(1, patch.RemovedCount);
        Assert.Equal(1, patch.AddedCount);
        Assert.Equal(2, patch.ReusedCount);
    }

    [Fact]
    public void BlockDiffIsEmptyForIdenticalDocuments()
    {
        var parser = new MarkdownParser();
        var document = parser.Parse("# same\n\nbody\n");

        var patch = BlockDiff.Compute(document, document);

        Assert.True(patch.IsEmpty);
        Assert.Equal(0, patch.AddedCount);
    }

    [Fact]
    public void StatisticsCountCjkPerCharacterAndLatinWords()
    {
        var statistics = DocumentStatistics.Compute("你好 world, it's fine.\n第二行");

        Assert.Equal(2, statistics.Lines);
        Assert.Equal(8, statistics.Words);
        Assert.Equal("你好 world, it's fine.\n第二行".Length - 1, statistics.Characters);
    }

    [Fact]
    public void EmptyTextHasOneLineAndNoWords()
    {
        var statistics = DocumentStatistics.Compute(string.Empty);

        Assert.Equal(0, statistics.Words);
        Assert.Equal(0, statistics.Characters);
        Assert.Equal(1, statistics.Lines);
    }

    [Fact]
    public void CodeHighlighterFindsKeywordsAndStrings()
    {
        var tokens = CodeHighlighter.Highlight("public string Name = \"x\"; // hi\n", "csharp");

        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Keyword && token.Text == "public");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.String && token.Text == "\"x\"");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Comment);
    }

    [Fact]
    public void CodeHighlighterHandlesXmlTags()
    {
        var tokens = CodeHighlighter.Highlight("<a href=\"x\">text</a>", "html");

        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Tag && token.Text == "a");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Attribute && token.Text == "href");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.String && token.Text == "\"x\"");
    }

    [Fact]
    public void CodeHighlighterFallsBackToPlainText()
    {
        var tokens = CodeHighlighter.Highlight("anything at all", "unknown-language");

        Assert.All(tokens, token => Assert.Equal(CodeTokenKind.Plain, token.Kind));
    }
}
