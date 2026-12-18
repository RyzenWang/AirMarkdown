using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;
using AirMarkdown.Core.Settings;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class SearchAndHistoryTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "AirMarkdownTests",
        "search-history-" + Guid.NewGuid().ToString("N"));

    public SearchAndHistoryTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void TextSearchHonorsOptionsAndWrapInputs()
    {
        const string text = "One fish, two Fish, FISHING, fish.";
        Assert.True(TextSearch.TryFindNext(text, "fish", 0, new TextSearchOptions(MatchCase: false), false, out var match));
        Assert.Equal(4, match.Index);

        Assert.True(TextSearch.TryFindNext(
            text, "fish", 4, new TextSearchOptions(MatchCase: true), false, out _));
        Assert.True(TextSearch.TryFindNext(
            text, "fish", 15, new TextSearchOptions(MatchCase: false, WholeWord: true), false, out _));

        Assert.False(TextSearch.TryFindNext(
            text, "FISH", 0, new TextSearchOptions(MatchCase: true, WholeWord: true), false, out _));
        Assert.True(TextSearch.TryFindNext(
            text, @"F\w+h", 0, new TextSearchOptions(MatchCase: true, Regex: true), false, out var regex));
        Assert.Equal(14, regex.Index);
        Assert.Equal(4, TextSearch.CountMatches(text, "fish", new TextSearchOptions()));
    }

    [Fact]
    public void FolderSearchFindsNestedMatchesWithLocation()
    {
        Directory.CreateDirectory(Path.Combine(_root, "nested"));
        File.WriteAllText(Path.Combine(_root, "one.md"), "# One\nfirst fish here\n");
        File.WriteAllText(Path.Combine(_root, "nested", "two.md"), "a Fish in a nested note\n");

        var hits = FolderSearch.Search(_root, "fish", new TextSearchOptions());

        Assert.Equal(2, hits.Count);
        Assert.Contains(hits, hit => hit.LineNumber == 2 && hit.Column == 7);
        Assert.Contains(hits, hit => hit.Path.EndsWith("two.md", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(Path.Combine(_root, "nested", "two.md"), FolderSearch.ListMarkdownFiles(_root));
    }

    [Fact]
    public async Task LocalHistoryKeepsNewestSnapshotsAndRestoresText()
    {
        var document = Path.Combine(_root, "doc.md");
        File.WriteAllText(document, "# doc\n");
        var history = new LocalHistory(Path.Combine(_root, "history"));

        for (var i = 0; i < LocalHistory.SnapshotsPerFile + 2; i++)
        {
            await history.RecordAsync(
                document,
                $"# version {i}\n",
                TextEncodingKind.Utf8,
                NewlineText.Lf);
        }

        var records = history.List(document);
        Assert.Equal(LocalHistory.SnapshotsPerFile, records.Count);
        Assert.NotEmpty(records);
        Assert.Contains(records, record => record.Text == "# version 21\n");
        Assert.DoesNotContain(records, record => record.Text == "# version 0\n");
        var loaded = history.Load(document, records[0].Id);
        Assert.NotNull(loaded);
        Assert.Equal(records[0].Text, loaded!.Text);
    }

    [Fact]
    public void NewSettingsRoundTripThroughNormalize()
    {
        var settings = new AppSettings
        {
            SidebarWidth = 999,
            AutoSave = true,
            HighContrast = true,
            SessionTabs =
            [
                new SessionTabState { Path = "a.md", CaretOffset = -4, ScrollOffset = 12 },
                new SessionTabState { Path = "a.md", CaretOffset = 9 }
            ]
        }.Normalize();

        Assert.Equal(360, settings.SidebarWidth);
        Assert.True(settings.AutoSave);
        Assert.True(settings.HighContrast);
        Assert.Single(settings.SessionTabs);
        Assert.Equal(0, settings.SessionTabs[0].CaretOffset);
    }

    [Fact]
    public void ScanVisibleFlattensOnlyExpandedDirectories()
    {
        var nested = Path.Combine(_root, "notes");
        var deep = Path.Combine(nested, "deep");
        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(_root, "root.md"), "# root\n");
        File.WriteAllText(Path.Combine(nested, "child.md"), "# child\n");
        File.WriteAllText(Path.Combine(deep, "deep.md"), "# deep\n");

        var collapsed = FolderScanner.ScanVisible(_root, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        Assert.DoesNotContain(collapsed, entry => entry.Name == "child.md");
        Assert.Contains(collapsed, entry => entry.Name == "notes" && entry.Depth == 0 && !entry.IsExpanded);

        var expanded = FolderScanner.ScanVisible(
            _root,
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { nested });
        Assert.Contains(expanded, entry => entry.Name == "notes" && entry.Depth == 0 && entry.IsExpanded);
        Assert.Contains(expanded, entry => entry.Name == "child.md" && entry.Depth == 1);
        Assert.DoesNotContain(expanded, entry => entry.Name == "deep.md");
    }

    [Fact]
    public void ShortcutOverridesAreTrimmedAndCaseInsensitive()
    {
        var settings = new AppSettings
        {
            ShortcutOverrides = new Dictionary<string, string>
            {
                [" commandPalette "] = " Ctrl+Alt+P ",
                ["save"] = ""
            }
        }.Normalize();

        Assert.Equal("Ctrl+Alt+P", settings.ShortcutOverrides["COMMANDPALETTE"]);
        Assert.Equal(string.Empty, settings.ShortcutOverrides["SAVE"]);
    }

    [Fact]
    public void TextDiffReportsRemovedAddedAndCommonLines()
    {
        var diff = TextDiff.Compare("alpha\nbeta\ngamma\n", "alpha\nBETA\ngamma\ndelta\n");

        Assert.Contains(diff, line => line.Kind == TextDiffLineKind.Same && line.Text == "alpha");
        Assert.Contains(diff, line => line.Kind == TextDiffLineKind.Removed && line.Text == "beta");
        Assert.Contains(diff, line => line.Kind == TextDiffLineKind.Added && line.Text == "BETA");
        Assert.Contains(diff, line => line.Kind == TextDiffLineKind.Added && line.Text == "delta");
        Assert.Contains(diff, line => line.Kind == TextDiffLineKind.Same && line.Text == "gamma");
    }

    [Fact]
    public async Task HistoryRecordIfChangedSkipsIdenticalTextAndKeepsSource()
    {
        var document = Path.Combine(_root, "history-diff.md");
        var history = new LocalHistory(Path.Combine(_root, "history-diff"));

        await history.RecordIfChangedAsync(document, "v1\n", TextEncodingKind.Utf8, NewlineText.Lf, "save");
        var duplicate = await history.RecordIfChangedAsync(
            document, "v1\n", TextEncodingKind.Utf8, NewlineText.Lf, "before-save");
        var next = await history.RecordIfChangedAsync(
            document, "v2\n", TextEncodingKind.Utf8, NewlineText.Lf, "before-save");

        Assert.Null(duplicate);
        Assert.NotNull(next);
        Assert.Equal("before-save", next!.Source);
        Assert.Equal(2, history.List(document).Count);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Best effort.
        }
    }
}
