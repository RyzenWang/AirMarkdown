using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Export;
using AirMarkdown.Core.Rendering;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class MathAndMermaidTests
{
    private static readonly MermaidPalette Palette = new(
        "#FBFAF7", "#1D232C", "#69645C", "#E3563B", "#69645C", "#F6F2EB", "#E0D9CD");

    private static BlockDocument Parse(string text) => new MarkdownParser().Parse(text);

    private static HtmlExportResult Export(string text, string language = "en") =>
        HtmlExporter.Export(
            Parse(text),
            new HtmlExportOptions("notes", language, Path.GetTempPath(), Path.GetTempPath()));

    [Fact]
    public void InlineMathBecomesAMathRun()
    {
        var paragraph = Assert.Single(Parse("Before $E = mc^2$ after.\n").Blocks);
        var math = Assert.Single(paragraph.Inlines, run => run.Kind == InlineKind.Math);

        Assert.Equal("E = mc^2", math.Text);
        Assert.False(math.DisplayMath);
    }

    [Fact]
    public void CurrencySignsAreNotTreatedAsMath()
    {
        var paragraph = Assert.Single(Parse("It costs $5 and $10 today.\n").Blocks);

        Assert.DoesNotContain(paragraph.Inlines, run => run.Kind == InlineKind.Math);
        Assert.Contains(paragraph.Inlines, run => run.Text.Contains("$5 and $10"));
    }

    [Fact]
    public void DollarBlockAndStandaloneDoubleDollarBecomeMathBlocks()
    {
        var block = Assert.Single(Parse("$$\n\\sum_{i=1}^{n} i\n$$\n").Blocks);
        Assert.Equal(BlockKind.MathBlock, block.Kind);
        Assert.Contains("\\sum_{i=1}^{n} i", block.Text);
        Assert.Equal("math", block.Info);

        var singleLine = Assert.Single(Parse("$$E = mc^2$$\n").Blocks);
        Assert.Equal(BlockKind.MathBlock, singleLine.Kind);
        Assert.Equal("E = mc^2", singleLine.Text);
    }

    [Theory]
    [InlineData("math")]
    [InlineData("latex")]
    [InlineData("tex")]
    [InlineData("Math")]
    public void MathFencesBecomeMathBlocks(string info)
    {
        var block = Assert.Single(Parse($"```{info}\nx^2 + y^2\n```\n").Blocks);

        Assert.Equal(BlockKind.MathBlock, block.Kind);
        Assert.Equal(info.ToLowerInvariant(), block.Info);
        Assert.Equal("x^2 + y^2", block.Text);
    }

    [Fact]
    public void MermaidFenceBecomesAMermaidBlock()
    {
        var block = Assert.Single(Parse("```mermaid\ngraph TD\n    A --> B\n```\n").Blocks);

        Assert.Equal(BlockKind.MermaidBlock, block.Kind);
        Assert.Equal("mermaid", block.Info);
        Assert.Equal("graph TD\n    A --> B", block.Text);
    }

    [Fact]
    public void DisplayMathInsideAListKeepsTheListMarker()
    {
        var item = Assert.Single(Parse("- $$x^2$$\n").Blocks);
        var math = Assert.Single(item.Inlines, run => run.Kind == InlineKind.Math);

        Assert.Equal(BlockKind.ListItem, item.Kind);
        Assert.Equal("•", item.Marker);
        Assert.True(math.DisplayMath);
    }

    [Fact]
    public void MathRendererProducesADataUriPng()
    {
        var ok = MathRenderer.TryRender(
            @"\frac{a}{b} + \sqrt{x^2 + y^2}",
            20,
            displayMath: true,
            "#17263B",
            out var image,
            out var error);

        Assert.True(ok, error);
        Assert.NotNull(image);
        Assert.Null(error);
        Assert.True(image!.Width > 20);
        Assert.True(image.Height > 10);
        Assert.True(image.Descent >= 0);
        Assert.StartsWith("data:image/png;base64,", image.DataUri);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, image.Png[..4]);
    }

    [Fact]
    public void MathRendererReportsInvalidTex()
    {
        var ok = MathRenderer.TryRender(@"\frac{a}{b", 20, displayMath: false, "#17263B", out var image, out var error);

        Assert.False(ok);
        Assert.Null(image);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void MermaidRendererProducesSvgAndPng()
    {
        var source = "graph TD\n    A[Start] --> B{Choice}\n    B -->|Yes| C[Done]\n    B -->|No| D[Retry]";
        var ok = MermaidDiagramRenderer.TryRenderSvg(source, Palette, out var diagram, out var error);

        Assert.True(ok, error);
        Assert.NotNull(diagram);
        Assert.True(diagram!.Width > 50);
        Assert.True(diagram.Height > 50);
        Assert.StartsWith("<svg", diagram.Source);
        Assert.DoesNotContain("<script", diagram.Source, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("color-mix(", diagram.Source, StringComparison.Ordinal);

        Assert.True(
            MermaidDiagramRenderer.TryRenderPng(source, Palette, out var image, out var pngError),
            pngError);
        Assert.NotNull(image);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, image!.Png[..4]);
        Assert.True(image.PixelWidth > 100);
        Assert.True(image.Width > 50);
    }

    [Fact]
    public void MermaidRendererReportsInvalidSource()
    {
        var ok = MermaidDiagramRenderer.TryRenderSvg("not a diagram", Palette, out var diagram, out var error);

        Assert.False(ok);
        Assert.Null(diagram);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [Fact]
    public void HtmlExportEmbedsMathAndMermaid()
    {
        var html = Export(
            "Inline math $x^2$ works.\n\n$$\n\\frac{a}{b}\n$$\n\n```mermaid\ngraph TD\n    A --> B\n```\n").Html;

        Assert.Contains("class=\"math math-inline\"", html);
        Assert.Contains("role=\"math\"", html);
        Assert.Contains("class=\"math-block ", html);
        Assert.Contains("data:image/png;base64,", html);
        Assert.Contains("prefers-color-scheme: dark", html);
        Assert.Contains("class=\"mermaid-block ", html);
        Assert.Contains("data:image/svg+xml;base64,", html);
        Assert.Contains("alt=\"Mermaid diagram\"", html);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void HtmlExportFallsBackToSourceWhenRenderingFails()
    {
        var html = Export(
            "$$\n\\frac{a}{b\n$$\n\n```mermaid\nnot a diagram\n```\n",
            "zh-CN").Html;

        Assert.Contains("数学公式无法渲染", html);
        Assert.Contains("math-source", html);
        Assert.Contains("Mermaid 图表无法渲染", html);
        Assert.Contains("language-mermaid", html);
        Assert.Contains("not a diagram", html);
    }
}
