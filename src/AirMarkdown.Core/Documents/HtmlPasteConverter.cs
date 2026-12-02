using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace AirMarkdown.Core.Documents;

/// <summary>
/// Converts the common subset of clipboard HTML into Markdown. It is deliberately small:
/// headings, paragraphs, emphasis, code, links and simple lists; anything else is stripped
/// to plain text so pasting never drops the content.
/// </summary>
public static partial class HtmlPasteConverter
{
    private static readonly string[] BlockTags =
    [
        "<p", "<div", "<h1", "<h2", "<h3", "<h4", "<h5", "<h6",
        "<ul", "<ol", "<li", "<pre", "<blockquote"
    ];

    public static bool LooksLikeHtml(string? text) =>
        !string.IsNullOrWhiteSpace(text) &&
        BlockTags.Any(tag => text.Contains(tag, StringComparison.OrdinalIgnoreCase));

    public static string Convert(string html)
    {
        var text = html;
        text = PreRegex().Replace(text, match =>
        {
            var language = CodeLanguageRegex().Match(match.Groups[1].Value).Groups[1].Value;
            var code = WebUtility.HtmlDecode(StripTags(match.Groups[2].Value)).Trim('\n');
            return "\n```" + language + "\n" + code + "\n```\n";
        });
        text = HeadingRegex().Replace(text, match =>
            "\n" + new string('#', int.Parse(match.Groups[1].Value)) + " " +
            match.Groups[2].Value.Trim() + "\n");
        text = StrongRegex().Replace(text, match => "**" + match.Groups[1].Value + "**");
        text = EmphasisRegex().Replace(text, match => "*" + match.Groups[1].Value + "*");
        text = CodeRegex().Replace(text, match => "`" + match.Groups[1].Value + "`");
        text = LinkRegex().Replace(text, match =>
            "[" + StripTags(match.Groups[2].Value).Trim() + "](" + match.Groups[1].Value + ")");
        text = ListItemRegex().Replace(text, "\n- ");
        text = BreakRegex().Replace(text, "\n");
        text = BlockEndRegex().Replace(text, "\n\n");
        text = StripTags(text);
        text = WebUtility.HtmlDecode(text);

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Select(line => line.TrimEnd())
            .ToList();
        var builder = new StringBuilder();
        var blank = true;
        foreach (var line in lines)
        {
            if (line.Trim().Length == 0)
            {
                if (!blank)
                {
                    builder.Append('\n');
                    blank = true;
                }

                continue;
            }

            if (!blank && builder.Length > 0)
            {
                builder.Append('\n');
            }

            builder.Append(line.TrimStart());
            blank = false;
        }

        return builder.ToString().Trim() + "\n";
    }

    private static string StripTags(string text) => TagRegex().Replace(text, string.Empty);

    [GeneratedRegex(@"<pre[^>]*>\s*<code([^>]*)>(.*?)</code>\s*</pre>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex PreRegex();

    [GeneratedRegex(@"class\s*=\s*[""'][^""']*language-([\w+-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex CodeLanguageRegex();

    [GeneratedRegex(@"<h([1-6])[^>]*>(.*?)</h\1>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"<(?:strong|b)[^>]*>(.*?)</(?:strong|b)>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex StrongRegex();

    [GeneratedRegex(@"<(?:em|i)[^>]*>(.*?)</(?:em|i)>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex EmphasisRegex();

    [GeneratedRegex(@"<code[^>]*>(.*?)</code>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex CodeRegex();

    [GeneratedRegex(@"<a[^>]*href\s*=\s*[""']([^""']*)[""'][^>]*>(.*?)</a>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"<li[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex ListItemRegex();

    [GeneratedRegex(@"<br\s*/?>|<div[^>]*>", RegexOptions.IgnoreCase)]
    private static partial Regex BreakRegex();

    [GeneratedRegex(@"</(?:p|div|h[1-6]|ul|ol|blockquote|pre)>", RegexOptions.IgnoreCase)]
    private static partial Regex BlockEndRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex TagRegex();
}
