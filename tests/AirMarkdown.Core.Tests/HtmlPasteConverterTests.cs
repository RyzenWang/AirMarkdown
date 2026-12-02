using AirMarkdown.Core.Documents;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class HtmlPasteConverterTests
{
    [Fact]
    public void CommonClipboardHtmlBecomesMarkdown()
    {
        const string html =
            "<h1>Title</h1><p>Hello <strong>world</strong> and <a href=\"https://example.com\">link</a>.</p>" +
            "<ul><li>one</li><li>two</li></ul>";

        var markdown = HtmlPasteConverter.Convert(html);

        Assert.Contains("# Title", markdown);
        Assert.Contains("**world**", markdown);
        Assert.Contains("[link](https://example.com)", markdown);
        Assert.Contains("- one", markdown);
        Assert.Contains("- two", markdown);
    }

    [Fact]
    public void PreCodeKeepsLanguageAndContent()
    {
        var markdown = HtmlPasteConverter.Convert(
            "<pre><code class=\"language-csharp\">var x = 1 &lt; 2;</code></pre>");

        Assert.Contains("```csharp", markdown);
        Assert.Contains("var x = 1 < 2;", markdown);
    }

    [Fact]
    public void PlainTextIsNotMistakenForHtml()
    {
        Assert.False(HtmlPasteConverter.LooksLikeHtml("a < b and c > d"));
        Assert.True(HtmlPasteConverter.LooksLikeHtml("<p>hello</p>"));
    }
}
