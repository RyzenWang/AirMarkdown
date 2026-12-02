using AirMarkdown.Core.Documents;

namespace AirMarkdown.Core.Tests;

public sealed class MarkdownSupportMatrixTests
{
    private static BlockDocument Parse(string text) => new MarkdownParser().Parse(text);

    [Fact]
    public void IndentedCodeBecomesCodeBlock()
    {
        var document = Parse("    var x = 1;\n    var y = 2;\n");

        var code = Assert.Single(document.Blocks);
        Assert.Equal(BlockKind.CodeBlock, code.Kind);
        Assert.Equal("var x = 1;\nvar y = 2;", code.Text);
        Assert.True(string.IsNullOrEmpty(code.Info));
    }

    [Fact]
    public void HardBreakIsFlattenedAsAHardLineBreak()
    {
        var document = Parse("line one  \nline two\n");
        var paragraph = Assert.Single(document.Blocks);

        Assert.Contains(paragraph.Inlines, run =>
            run.Kind == InlineKind.LineBreak && run.HardBreak);
    }

    [Fact]
    public void AutolinkBecomesAClickableLink()
    {
        var document = Parse("<https://example.com>\n");
        var paragraph = Assert.Single(document.Blocks);

        var link = Assert.Single(paragraph.Inlines);
        Assert.Equal(InlineKind.Link, link.Kind);
        Assert.Equal("https://example.com", link.Url);
    }

    [Fact]
    public void ThematicBreakBecomesItsOwnBlock()
    {
        var document = Parse("before\n\n---\n\nafter\n");

        Assert.Equal(BlockKind.ThematicBreak, document.Blocks[1].Kind);
        Assert.Equal(3, document.Blocks.Count);
    }

    [Fact]
    public void FootnoteSyntaxDoesNotCreateASpecialBlock()
    {
        var document = Parse("Text with a footnote.[^1]\n\n[^1]: note\n");

        Assert.DoesNotContain(document.Blocks, block =>
            block.Kind is BlockKind.Table or BlockKind.HtmlBlock);
        Assert.Contains(document.Blocks, block => block.Kind == BlockKind.Paragraph);
    }

    [Fact]
    public void MathFenceStaysAnOrdinaryCodeBlock()
    {
        var document = Parse("```math\nx^2 + y^2\n```\n");
        var code = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.CodeBlock, code.Kind);
        Assert.Equal("math", code.Info);
        Assert.Equal("x^2 + y^2", code.Text);
    }

    [Fact]
    public void FrontMatterIsParsedAsOrdinaryTextWithoutCrashing()
    {
        var document = Parse("---\ntitle: Test\n---\n\n# Body\n");

        Assert.NotEmpty(document.Blocks);
        Assert.Contains(document.Blocks, block => block.Kind == BlockKind.Heading);
    }

    [Fact]
    public void SetextHeadingIsAH2()
    {
        var document = Parse("Title\n=====\n");
        var heading = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Heading, heading.Kind);
        Assert.Equal(1, heading.Level);
    }

    [Fact]
    public void FootnoteDefinitionIsDroppedInsteadOfRendered()
    {
        var document = Parse("Text[^1]\n\n[^1]: note\n");
        var paragraph = Assert.Single(document.Blocks);

        // Markdig reads the second line as a link reference definition, so the visible text
        // loses its brackets and the definition itself never becomes a block.
        Assert.Equal(BlockKind.Paragraph, paragraph.Kind);
        Assert.Equal("Text^1", string.Concat(paragraph.Inlines.Select(run => run.Text)));
        Assert.DoesNotContain(paragraph.Inlines, run => run.Text.Contains("note", StringComparison.Ordinal));
    }

    [Fact]
    public void FrontMatterWithoutBlankLinesBecomesASetextHeading()
    {
        var document = Parse("---\ntitle: Test\n---\n\n# Body\n");

        Assert.Equal(BlockKind.ThematicBreak, document.Blocks[0].Kind);
        Assert.Equal(BlockKind.Heading, document.Blocks[1].Kind);
        Assert.Equal(2, document.Blocks[1].Level);
        Assert.Equal("title: Test", document.Blocks[1].HeadingText);
    }

    [Fact]
    public void InlineImageStaysAnInlineRun()
    {
        var document = Parse("Before ![alt](a.png) after\n");
        var paragraph = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Paragraph, paragraph.Kind);
        Assert.Contains(paragraph.Inlines, run => run.Kind == InlineKind.Image && run.Text == "alt");
    }
}
