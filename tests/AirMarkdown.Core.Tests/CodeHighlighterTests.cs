using AirMarkdown.Core.Documents;

namespace AirMarkdown.Core.Tests;

public sealed class CodeHighlighterTests
{
    [Theory]
    [InlineData("yaml", "enabled: true", "true")]
    [InlineData("toml", "enabled = true", "true")]
    [InlineData("rust", "fn main() {}", "fn")]
    [InlineData("go", "func main() {}", "func")]
    [InlineData("java", "public class Widget {}", "public")]
    [InlineData("kotlin", "fun main() {}", "fun")]
    [InlineData("swift", "func render() {}", "func")]
    [InlineData("php", "<?php function render() {}", "function")]
    [InlineData("ruby", "def render", "def")]
    [InlineData("c", "int main(void) {}", "int")]
    [InlineData("cpp", "class Widget {};", "class")]
    [InlineData("powershell", "function Get-Thing {}", "function")]
    [InlineData("dockerfile", "FROM alpine:3.20", "FROM")]
    [InlineData("csharp", "public string Name { get; set; }", "public")]
    public void KeywordsAreHighlighted(string language, string code, string keyword)
    {
        var tokens = CodeHighlighter.Highlight(code, language);

        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Keyword && token.Text == keyword);
    }

    [Theory]
    [InlineData("yaml", "key: value # note", "# note")]
    [InlineData("toml", "key = \"value\" # note", "# note")]
    [InlineData("rust", "// note", "// note")]
    [InlineData("go", "// note", "// note")]
    [InlineData("java", "// note", "// note")]
    [InlineData("kotlin", "// note", "// note")]
    [InlineData("swift", "// note", "// note")]
    [InlineData("php", "// note", "// note")]
    [InlineData("ruby", "# note", "# note")]
    [InlineData("c", "// note", "// note")]
    [InlineData("cpp", "// note", "// note")]
    [InlineData("powershell", "# note", "# note")]
    [InlineData("dockerfile", "# note", "# note")]
    [InlineData("csharp", "// note", "// note")]
    public void CommentsAreHighlighted(string language, string code, string comment)
    {
        var tokens = CodeHighlighter.Highlight(code, language);

        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Comment && token.Text == comment);
    }

    [Fact]
    public void DiffLinesAreColouredByPrefix()
    {
        const string patch = """
            diff --git a/notes.txt b/notes.txt
            index 1111111..2222222 100644
            --- a/notes.txt
            +++ b/notes.txt
            @@ -1,2 +1,2 @@
             unchanged
            -old line
            +new line
            """;

        var tokens = CodeHighlighter.Highlight(patch, "diff");

        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Tag && token.Text == "diff --git a/notes.txt b/notes.txt");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Tag && token.Text == "index 1111111..2222222 100644");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Tag && token.Text == "--- a/notes.txt");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Tag && token.Text == "+++ b/notes.txt");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Number && token.Text == "@@ -1,2 +1,2 @@");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Comment && token.Text == "-old line");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Keyword && token.Text == "+new line");
        Assert.Contains(tokens, token => token.Kind == CodeTokenKind.Plain && token.Text.Contains("unchanged", StringComparison.Ordinal));
        Assert.Equal(patch, string.Concat(tokens.Select(token => token.Text)));
    }

    [Fact]
    public void HtmlAndXmlKeepTokenizingTags()
    {
        var html = CodeHighlighter.Highlight("<a href=\"x\">text</a>", "html");
        var xml = CodeHighlighter.Highlight("<root attr=\"1\" />", "xml");

        Assert.Contains(html, token => token.Kind == CodeTokenKind.Tag && token.Text == "a");
        Assert.Contains(html, token => token.Kind == CodeTokenKind.Attribute && token.Text == "href");
        Assert.Contains(xml, token => token.Kind == CodeTokenKind.Tag && token.Text == "root");
        Assert.Contains(xml, token => token.Kind == CodeTokenKind.Attribute && token.Text == "attr");
    }

    [Theory]
    [InlineData("yml", "key: true", "yaml")]
    [InlineData("rs", "let x = 1;", "rust")]
    [InlineData("golang", "package main", "go")]
    [InlineData("kt", "fun main() {}", "kotlin")]
    [InlineData("kts", "fun main() {}", "kotlin")]
    [InlineData("rb", "def f; end", "ruby")]
    [InlineData("c++", "class Widget {};", "cpp")]
    [InlineData("C++", "class Widget {};", "cpp")]
    [InlineData("cc", "class Widget {};", "cpp")]
    [InlineData("h", "class Widget {};", "cpp")]
    [InlineData("hpp", "class Widget {};", "cpp")]
    [InlineData("PS1", "function Get-Thing {}", "powershell")]
    [InlineData("pwsh", "function Get-Thing {}", "powershell")]
    [InlineData("docker", "FROM alpine", "dockerfile")]
    [InlineData("cfg", "; note", "ini")]
    [InlineData("conf", "; note", "ini")]
    [InlineData("patch", "+added", "diff")]
    [InlineData("htm", "<p>x</p>", "html")]
    [InlineData("xaml", "<root />", "xml")]
    [InlineData("svg", "<svg />", "xml")]
    public void AliasesResolveToTheirCanonicalLanguage(string alias, string code, string canonical)
    {
        Assert.Equal(TokenSignature(code, canonical), TokenSignature(code, alias));
    }

    [Fact]
    public void UnknownLanguageFallsBackToASinglePlainToken()
    {
        var tokens = CodeHighlighter.Highlight("anything at all", "brainfuck");

        var token = Assert.Single(tokens);
        Assert.Equal(CodeTokenKind.Plain, token.Kind);
        Assert.Equal("anything at all", token.Text);
    }

    private static string TokenSignature(string code, string language) =>
        string.Join("|", CodeHighlighter.Highlight(code, language).Select(token => $"{token.Kind}:{token.Text}"));
}
