using AirMarkdown.Core.Documents;

namespace AirMarkdown.Core.Tests;

/// <summary>
/// Keeps <c>tests/Assets/sample.md</c> honest: it is the manual showcase document, so it must
/// contain one example of every block and inline kind the app claims to support.
/// </summary>
public sealed class ShowcaseSampleTests
{
    private static string SamplePath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "AirMarkdown.sln")))
        {
            directory = directory.Parent;
        }

        Assert.NotNull(directory);
        return Path.Combine(directory!.FullName, "tests", "Assets", "sample.md");
    }

    private static BlockDocument ParseSample() =>
        new MarkdownParser().Parse(File.ReadAllText(SamplePath()));

    [Fact]
    public void ShowcaseCoversEveryBlockKind()
    {
        var blocks = ParseSample().Blocks;
        var kinds = blocks.Select(block => block.Kind).ToHashSet();

        Assert.Equal(
            [
                BlockKind.Paragraph,
                BlockKind.Heading,
                BlockKind.CodeBlock,
                BlockKind.ListItem,
                BlockKind.Table,
                BlockKind.ThematicBreak,
                BlockKind.HtmlBlock,
                BlockKind.Image,
                BlockKind.FrontMatter,
                BlockKind.FootnoteDefinition,
                BlockKind.DefinitionTerm,
                BlockKind.DefinitionItem,
                BlockKind.MathBlock,
                BlockKind.MermaidBlock
            ],
            kinds.OrderBy(kind => (int)kind));
    }

    [Fact]
    public void ShowcaseCoversEveryInlineKind()
    {
        var runs = ParseSample().Blocks.SelectMany(block => block.Inlines).ToArray();
        var kinds = runs.Select(run => run.Kind).ToHashSet();

        Assert.Contains(InlineKind.Text, kinds);
        Assert.Contains(InlineKind.Code, kinds);
        Assert.Contains(InlineKind.Link, kinds);
        Assert.Contains(InlineKind.Image, kinds);
        Assert.Contains(InlineKind.Html, kinds);
        Assert.Contains(InlineKind.LineBreak, kinds);
        Assert.Contains(InlineKind.FootnoteRef, kinds);
        Assert.Contains(InlineKind.Math, kinds);
        Assert.Contains(runs, run => run.Keyboard && run.Text.Contains("Ctrl", StringComparison.Ordinal));
        Assert.Contains(runs, run => run.Marked);
        Assert.Contains(runs, run => run.Subscript);
        Assert.Contains(runs, run => run.Superscript);
        Assert.Contains(runs, run => run.Underline);
        Assert.Contains(runs, run => run.Strikethrough && run.Text == "删除");

        Assert.Contains(runs, run => run.Kind == InlineKind.LineBreak && run.HardBreak);
    }

    [Fact]
    public void ShowcaseCoversEveryAlertKindAndTaskState()
    {
        var blocks = ParseSample().Blocks;

        foreach (var expected in Enum.GetValues<AlertKind>().Where(kind => kind != AlertKind.None))
        {
            Assert.Contains(blocks, block => block.Alert == expected);
        }

        Assert.Contains(blocks, block => block.IsTask && block.TaskChecked);
        Assert.Contains(blocks, block => block.IsTask && !block.TaskChecked);
    }

    [Fact]
    public void ShowcaseCoversEveryHighlightedLanguage()
    {
        string[] expected =
        [
            "csharp", "json", "javascript", "typescript", "html", "xml", "css", "bash", "python", "sql",
            "markdown", "yaml", "toml", "rust", "go", "java", "kotlin", "swift", "php", "ruby",
            "c", "cpp", "powershell", "dockerfile", "ini", "diff"
        ];

        var languages = ParseSample().Blocks
            .Where(block => block.Kind == BlockKind.CodeBlock)
            .Select(block => block.Info)
            .Where(info => !string.IsNullOrEmpty(info))
            .ToHashSet();

        foreach (var language in expected)
        {
            Assert.Contains(language, languages);
        }
    }

    [Fact]
    public void ShowcaseCoversImagesAnchorsAndFrontMatter()
    {
        var document = ParseSample();

        Assert.Contains(document.Blocks, block => block.Kind == BlockKind.Image && block.ImageUrl == "image.png");
        Assert.Contains(
            document.Blocks.SelectMany(block => block.Inlines),
            run => run.Kind == InlineKind.Image && run.Url == "image.png");

        Assert.Contains(document.Blocks, block => block.Kind == BlockKind.FrontMatter && block.Text.Contains("title:"));
        Assert.Contains(document.Outline, item => !string.IsNullOrEmpty(item.Anchor));

        var headingAnchors = document.Outline.Select(item => item.Anchor).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(document.Outline.Count, headingAnchors.Count);
    }

    [Fact]
    public void ShowcaseCoversInlineExtrasAndNestedContinuations()
    {
        var document = ParseSample();
        var runs = document.Blocks.SelectMany(block => block.Inlines).ToArray();

        Assert.Contains(runs, run => run.Marked);
        Assert.Contains(runs, run => run.Superscript);
        Assert.Contains(runs, run => run.Subscript);
        Assert.Contains(runs, run => run.Inserted);
        Assert.Contains(runs, run => run.Text.Contains("😄", StringComparison.Ordinal));

        Assert.Contains(
            document.Blocks,
            block => block.Kind == BlockKind.Image && block.ImageWidth > 0 && !string.IsNullOrEmpty(block.ImageLink));
        Assert.Contains(document.Blocks, block => block.FootnoteContinuation);
        Assert.Contains(document.Blocks, block => block.DefinitionContinuation);
    }
}
