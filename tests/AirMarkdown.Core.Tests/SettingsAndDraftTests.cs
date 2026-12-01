using AirMarkdown.Core.Files;
using AirMarkdown.Core.Settings;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class SettingsAndDraftTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public SettingsAndDraftTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void SettingsRoundTripKeepsValues()
    {
        var store = new SettingsStore(_root);
        var settings = new AppSettings
        {
            Language = "zh-CN",
            Theme = "Dark",
            EditorFontSize = 16,
            ShowLineNumbers = true,
            WordWrap = false,
            SplitRatio = 0.62,
            LastFolder = _root,
            LastFile = Path.Combine(_root, "x.md"),
            RestoreLastFile = false,
            WindowWidth = 1300,
            WindowHeight = 900,
            WindowMaximized = true
        };
        settings.RememberFile(Path.Combine(_root, "x.md"));
        settings.RememberFile(Path.Combine(_root, "y.md"));

        store.Save(settings);
        var loaded = store.Load();

        Assert.Equal("zh-CN", loaded.Language);
        Assert.Equal("Dark", loaded.Theme);
        Assert.Equal(16, loaded.EditorFontSize);
        Assert.True(loaded.ShowLineNumbers);
        Assert.False(loaded.WordWrap);
        Assert.Equal(0.62, loaded.SplitRatio);
        Assert.False(loaded.RestoreLastFile);
        Assert.Equal(1300, loaded.WindowWidth);
        Assert.True(loaded.WindowMaximized);
        Assert.Equal([Path.Combine(_root, "y.md"), Path.Combine(_root, "x.md")], loaded.RecentFiles);
    }

    [Fact]
    public void CorruptSettingsFallBackToBackup()
    {
        var store = new SettingsStore(_root);
        var first = new AppSettings { Theme = "Light", EditorFontSize = 15 };
        store.Save(first);
        var second = new AppSettings { Theme = "Dark", EditorFontSize = 18 };
        store.Save(second);

        File.WriteAllText(store.SettingsPath, "{ not json");

        var loaded = store.Load();

        Assert.Equal("Light", loaded.Theme);
        Assert.Equal(15, loaded.EditorFontSize);
    }

    [Fact]
    public void NormalizeClampsAndDeduplicatesRecentFiles()
    {
        var settings = new AppSettings
        {
            Theme = "Weird",
            Language = "zh",
            EditorFontSize = 400,
            SplitRatio = 0.99,
            WindowWidth = 10,
            RecentFiles = ["a", "a", "b", "c", "d", "e", "f", "g", "h", "i", "j", "k"]
        };

        settings.Normalize();

        Assert.Equal("System", settings.Theme);
        Assert.Equal("zh-CN", settings.Language);
        Assert.Equal(36, settings.EditorFontSize);
        Assert.Equal(0.75, settings.SplitRatio);
        Assert.Equal(640, settings.WindowWidth);
        Assert.Equal(AppSettings.RecentFilesLimit, settings.RecentFiles.Count);
        Assert.Equal("a", settings.RecentFiles[0]);
    }

    [Fact]
    public async Task DraftsRoundTripAndDelete()
    {
        var store = new DraftStore(Path.Combine(_root, "drafts"));
        var path = Path.Combine(_root, "doc.md");

        var saved = await store.SaveAsync(path, "unsaved text", TextEncodingKind.Utf8, NewlineText.Lf);
        var list = store.List();

        var draft = Assert.Single(list);
        Assert.Equal(path, draft.OriginalPath);
        Assert.Equal("unsaved text", draft.Text);
        Assert.Equal(TextEncodingKind.Utf8, draft.Encoding);

        store.Delete(saved);
        Assert.Empty(store.List());
    }

    [Fact]
    public void UntitledDraftUsesOneStableId()
    {
        Assert.Equal(DraftStore.IdFor(null), DraftStore.IdFor(string.Empty));
        Assert.Equal("untitled", DraftStore.IdFor(null));
    }

    [Fact]
    public void FolderScannerListsDirectoriesFirstAndSortsNaturally()
    {
        Directory.CreateDirectory(Path.Combine(_root, "ch10"));
        Directory.CreateDirectory(Path.Combine(_root, "ch2"));
        Directory.CreateDirectory(Path.Combine(_root, ".hidden"));
        File.WriteAllText(Path.Combine(_root, "ch10.md"), "x");
        File.WriteAllText(Path.Combine(_root, "ch2.md"), "x");
        File.WriteAllText(Path.Combine(_root, "ch1.md"), "x");
        File.WriteAllText(Path.Combine(_root, "notes.txt"), "x");
        File.WriteAllText(Path.Combine(_root, ".hidden.md"), "x");

        var entries = FolderScanner.Scan(_root);

        Assert.Equal(
            ["ch2", "ch10", "ch1.md", "ch2.md", "ch10.md"],
            entries.Select(entry => entry.Name).ToArray());
        Assert.All(entries, entry => Assert.DoesNotContain("hidden", entry.Name, StringComparison.OrdinalIgnoreCase));
        Assert.All(entries, entry => Assert.DoesNotContain(".txt", entry.Name, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void NaturalComparerHandlesNumbersAndCase()
    {
        var values = new[] { "ch10", "ch2", "ch1", "A", "a", "b" };
        Array.Sort(values, NaturalNameComparer.Instance);

        Assert.Equal(["A", "a", "b", "ch1", "ch2", "ch10"], values);
    }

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
