using System.Xml;
using AvaloniaEdit;
using AvaloniaEdit.Highlighting;
using AvaloniaEdit.Highlighting.Xshd;
using Avalonia.Media;

namespace AirMarkdown.App.Editing;

/// <summary>
/// Markdown syntax highlighting built from an XSHD definition at runtime. The colors
/// follow the current theme, so switching light/dark also recolors the editor.
/// </summary>
public static class MarkdownHighlighting
{
    private static IHighlightingDefinition? _light;
    private static IHighlightingDefinition? _dark;

    public static IHighlightingDefinition For(bool isDark) =>
        isDark ? _dark ??= Build(isDark) : _light ??= Build(isDark);

    public static void Apply(TextEditor editor, bool isDark) =>
        editor.SyntaxHighlighting = For(isDark);

    private static IHighlightingDefinition Build(bool isDark)
    {
        var heading = isDark ? "#9AC1FF" : "#2457C4";
        var code = isDark ? "#73D2E5" : "#0B6880";
        var secondary = isDark ? "#A1B6D2" : "#5D6F87";
        var tertiary = isDark ? "#8599B4" : "#66788E";
        var plain = isDark ? "#E9F1FD" : "#17263B";

        var xml = $$"""
            <?xml version="1.0"?>
            <SyntaxDefinition name="Markdown" extensions=".md;.markdown;.mdown;.mkd"
                              xmlns="http://icsharpcode.net/sharpdevelop/syntaxdefinition/2008">
              <Color name="Plain" foreground="{{plain}}" />
              <Color name="Heading" foreground="{{heading}}" fontWeight="bold" />
              <Color name="CodeBlock" foreground="{{secondary}}" />
              <Color name="Code" foreground="{{code}}" />
              <Color name="Link" foreground="{{heading}}" />
              <Color name="Quote" foreground="{{secondary}}" />
              <Color name="List" foreground="{{secondary}}" />
              <Color name="Rule" foreground="{{tertiary}}" />
              <Color name="Comment" foreground="{{tertiary}}" fontStyle="italic" />
              <Color name="Emphasis" foreground="{{plain}}" fontStyle="italic" />
              <Color name="Bold" foreground="{{plain}}" fontWeight="bold" />
              <Color name="Strike" foreground="{{tertiary}}" />
              <Color name="Html" foreground="{{tertiary}}" />
              <RuleSet>
                <Span color="CodeBlock" begin="```" end="```" multiline="true" />
                <Rule color="Heading">[#]{1,6}\s.*</Rule>
                <Rule color="Heading">={3,}|-{3,}</Rule>
                <Rule color="Quote">&gt;.*</Rule>
                <Rule color="Rule">(\*{3,}|-{3,}|_{3,})</Rule>
                <Rule color="List">\s*([-*+]|[0-9]+[.)])\s</Rule>
                <Rule color="Link">\[[^\]]*\]\([^)]*\)</Rule>
                <Rule color="Code">`[^`]+`</Rule>
                <Rule color="Bold">\*\*[^*]+\*\*|__[^_]+__</Rule>
                <Rule color="Emphasis">\*[^*]+\*|_[^_]+_</Rule>
                <Rule color="Strike">~~[^~]+~~</Rule>
                <Rule color="Html">&lt;/?[A-Za-z][^&gt;]*&gt;</Rule>
              </RuleSet>
            </SyntaxDefinition>
            """;

        using var reader = XmlReader.Create(new StringReader(xml));
        return HighlightingLoader.Load(reader, HighlightingManager.Instance);
    }
}
