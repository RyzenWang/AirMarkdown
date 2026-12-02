using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Export;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class HtmlExportTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public HtmlExportTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void ExportUsesFirstHeadingAsTitleAndEscapesText()
    {
        var document = new MarkdownParser().Parse("# A < B\n\nText & more\n");

        var result = Export(document);

        Assert.Contains("<title>A &lt; B</title>", result.Html);
        Assert.Contains("Text &amp; more", result.Html);
        Assert.Contains("<html lang=\"en\">", result.Html);
        Assert.Contains("<style>", result.Html);
        Assert.DoesNotContain("<script", result.Html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExportFallsBackToFileNameWhenThereIsNoH1()
    {
        var document = new MarkdownParser().Parse("## only h2\n");
        var result = Export(document, title: "notes.md");

        Assert.Contains("<title>notes.md</title>", result.Html);
    }

    [Fact]
    public void ExportEmbedsSmallLocalImagesAsBase64()
    {
        var imagePath = Path.Combine(_root, "pixel.png");
        File.WriteAllBytes(imagePath, Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAFgwJ/lK3Z3wAAAABJRU5ErkJggg=="));

        var document = new MarkdownParser().Parse("![pixel](pixel.png)\n");
        var result = Export(document);

        Assert.Equal(1, result.EmbeddedImageCount);
        Assert.Contains("src=\"data:image/png;base64,", result.Html);
        Assert.Contains("alt=\"pixel\"", result.Html);
    }

    [Fact]
    public void ExportNeverLoadsRemoteImages()
    {
        var document = new MarkdownParser().Parse("![x](https://example.com/x.png)\n");

        var result = Export(document, language: "zh-CN");
        Assert.Contains("远程图片不加载", result.Html);
        Assert.DoesNotContain("src=\"https://example.com", result.Html);
        Assert.Equal(1, result.PlaceholderCount);
    }

    [Fact]
    public void ExportShowsPlaceholderForMissingLocalImages()
    {
        var document = new MarkdownParser().Parse("![x](missing.png)\n");

        var result = Export(document, language: "zh-CN");

        Assert.Contains("找不到图片", result.Html);
        Assert.Contains("missing.png", result.Html);
    }

    [Fact]
    public void ExportRendersTablesListsAndCode()
    {
        var document = new MarkdownParser().Parse(
            "- [x] done\n\n| a | b |\n|--|--|\n| 1 | 2 |\n\n```csharp\nvar x = 1;\n```\n");

        var result = Export(document);

        Assert.Contains("<input type=\"checkbox\" disabled checked", result.Html);
        Assert.Contains("<table", result.Html);
        Assert.Contains("<th", result.Html);
        Assert.Contains("tok-keyword", result.Html);
        Assert.Contains("language-csharp", result.Html);
    }

    [Fact]
    public void ExportMarksInlineHtmlAsText()
    {
        var document = new MarkdownParser().Parse("hello <b>bold</b>\n");

        var result = Export(document, language: "zh-CN");

        Assert.Contains("内联 HTML 未渲染", result.Html);
        Assert.Contains("&lt;b&gt;", result.Html);
        Assert.DoesNotContain("<b>bold</b>", result.Html);
    }

    [Fact]
    public void ExportRejectsJavascriptHrefs()
    {
        var document = new MarkdownParser().Parse("[x](javascript:alert(1))\n");

        var result = Export(document);

        Assert.DoesNotContain("href=\"javascript:", result.Html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExportUsesFrontMatterTitleAndSkipsMetadata()
    {
        var document = new MarkdownParser().Parse("---\ntitle: My Doc\ntags: [a, b]\n---\n\n# Body\n");

        var result = Export(document);

        Assert.Contains("<title>My Doc</title>", result.Html);
        Assert.DoesNotContain("tags:", result.Html);
    }

    [Fact]
    public void ExportRendersFootnotes()
    {
        var document = new MarkdownParser().Parse("Text[^a].\n\n[^a]: note a\n");

        var result = Export(document);

        Assert.Contains("<sup class=\"footnote-ref\" id=\"fnref1\"><a href=\"#fn1\">1</a></sup>", result.Html);
        Assert.Contains("<section class=\"footnotes\"><h2>Footnotes</h2><ol>", result.Html);
        Assert.Contains("<li id=\"fn1\" class=\"footnote\">", result.Html);
        Assert.Contains("<a class=\"footnote-back\" href=\"#fnref1\"", result.Html);
        Assert.Contains("note a", result.Html);
    }

    [Fact]
    public void ExportRendersDefinitionLists()
    {
        var document = new MarkdownParser().Parse("Term\n: first definition\n: second definition\n");

        var result = Export(document);

        Assert.Contains("<dl class=\"definition-list\">", result.Html);
        Assert.Contains("<dt class=\"block\">Term</dt>", result.Html);
        Assert.Contains("<dd class=\"block\">first definition", result.Html);
        Assert.Contains("second definition", result.Html);
    }

    [Fact]
    public void ExportRendersAlerts()
    {
        var document = new MarkdownParser().Parse("> [!WARNING]\n> body text\n");

        var result = Export(document);

        Assert.Contains("<div class=\"alert alert-warning\">", result.Html);
        Assert.Contains("<p class=\"alert-label\">WARNING</p>", result.Html);
        Assert.Contains("body text", result.Html);
        Assert.DoesNotContain("[!WARNING]", result.Html);
    }

    [Fact]
    public void ExportAddsHeadingAnchors()
    {
        var document = new MarkdownParser().Parse("# Hello, World!\n");

        var result = Export(document);

        Assert.Contains("<h1 id=\"hello-world\"", result.Html);
    }

    [Fact]
    public void ExportRendersInlineExtrasAndLinkTitle()
    {
        var document = new MarkdownParser().Parse("==m== ^s^ ~b~ ++i++ [link](https://example.com \"tip\")\n");

        var result = Export(document);

        Assert.Contains("<mark>m</mark>", result.Html);
        Assert.Contains("<sup>s</sup>", result.Html);
        Assert.Contains("<sub>b</sub>", result.Html);
        Assert.Contains("<ins>i</ins>", result.Html);
        Assert.Contains("title=\"tip\"", result.Html);
    }

    [Fact]
    public void ExportRendersNestedLists()
    {
        var document = new MarkdownParser().Parse("- first\n  - nested\n- second\n");

        var result = Export(document);

        Assert.Contains("<ul>\n<li>first\n<ul>\n<li>nested", result.Html);
        Assert.Contains("</ul>\n</li>\n<li>second", result.Html);
    }

    [Fact]
    public void ExportRendersOrderedListStart()
    {
        var document = new MarkdownParser().Parse("3. three\n4. four\n");

        var result = Export(document);

        Assert.Contains("<ol start=\"3\">", result.Html);
    }

    [Fact]
    public void ExportRendersImageAttributesAndLink()
    {
        File.WriteAllBytes(
            Path.Combine(_root, "pixel.png"),
            Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAFgwJ/lK3Z3wAAAABJRU5ErkJggg=="));

        var document = new MarkdownParser().Parse("[![alt](pixel.png){width=120 align=center}](https://example.com)\n");

        var result = Export(document);

        Assert.Contains("width=\"120\"", result.Html);
        Assert.Contains("class=\"block image-center\"", result.Html);
        Assert.Contains("<a href=\"https://example.com\"><img", result.Html);
    }

    [Fact]
    public void ExportRendersPercentImageWidth()
    {
        File.WriteAllBytes(
            Path.Combine(_root, "pixel.png"),
            Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAFgwJ/lK3Z3wAAAABJRU5ErkJggg=="));

        var document = new MarkdownParser().Parse("![alt](pixel.png){width=50%}\n");

        var result = Export(document);

        Assert.Contains("style=\"width:50%\"", result.Html);
    }

    [Fact]
    public void ExportRendersInlineHtmlSubset()
    {
        var document = new MarkdownParser().Parse("Press <kbd>Ctrl</kbd>, <mark>this</mark>, <u>under</u>.\n");

        var result = Export(document);

        Assert.Contains("<kbd>Ctrl</kbd>", result.Html);
        Assert.Contains("<mark>this</mark>", result.Html);
        Assert.Contains("<u>under</u>", result.Html);
    }

    [Fact]
    public void ExportKeepsFootnoteListInsideTheItem()
    {
        var document = new MarkdownParser().Parse("Text[^1]\n\n[^1]: before\n\n    - one\n");

        var result = Export(document);
        var start = result.Html.IndexOf("<li id=\"fn1\"", StringComparison.Ordinal);
        var end = result.Html.IndexOf("</ol></section>", start, StringComparison.Ordinal);
        var item = result.Html[start..end];

        Assert.Contains("<ul>", item);
        Assert.Contains("one", item);
        Assert.Contains("footnote-back", item);
    }

    [Fact]
    public void ExportRendersTableLineBreaks()
    {
        var document = new MarkdownParser().Parse("| a | b |\n|--|--|\n| line<br>break | x |\n");

        var result = Export(document);

        Assert.Contains("line<br>break", result.Html);
        Assert.DoesNotContain("Inline HTML is shown as text", result.Html);
    }

    private HtmlExportResult Export(BlockDocument document, string language = "en", string title = "doc.md") =>
        HtmlExporter.Export(
            document,
            new HtmlExportOptions(title, language, _root, _root));

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Test cleanup is best effort.
        }
    }
}
