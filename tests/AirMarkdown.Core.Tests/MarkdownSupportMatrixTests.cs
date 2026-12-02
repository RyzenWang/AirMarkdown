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
    public void FootnoteSyntaxCreatesDefinitionsAndReferences()
    {
        var document = Parse("Text with a footnote.[^1]\n\n[^1]: note\n");

        Assert.Contains(document.Blocks, block => block.Kind == BlockKind.FootnoteDefinition);
        Assert.Contains(
            document.Blocks.SelectMany(block => block.Inlines),
            run => run.Kind == InlineKind.FootnoteRef);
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
    public void SetextHeadingIsAH2()
    {
        var document = Parse("Title\n=====\n");
        var heading = Assert.Single(document.Blocks);

        Assert.Equal(BlockKind.Heading, heading.Kind);
        Assert.Equal(1, heading.Level);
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
