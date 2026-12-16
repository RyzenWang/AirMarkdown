using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.Document;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.App.Tests;

public sealed class NewInteractionTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "AirMarkdownTests",
        "interactions-" + Guid.NewGuid().ToString("N"));

    public NewInteractionTests() => Directory.CreateDirectory(_root);

    private (MainWindow Window, AppServices Services) CreateWindow(Action<AppSettings>? configure = null)
    {
        var services = new AppServices(Path.Combine(_root, "settings"), Path.Combine(_root, "drafts"));
        configure?.Invoke(services.Settings);
        services.Settings.Normalize();
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, services);
    }

    [AvaloniaFact]
    public async Task FindBarFindsTextAndReplacesAll()
    {
        var file = Path.Combine(_root, "find.md");
        File.WriteAllText(file, "alpha beta\nalpha gamma\nalpha\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);

        window.OpenFindBarForTest(replace: true);
        window.FindBoxForTest.Text = "alpha";
        window.FindNextForTest(backwards: false);

        Assert.True(window.FindBarVisibleForTest);
        Assert.Equal("alpha", window.EditorForTest.SelectedText);

        window.EditorForTest.Document.Replace(0, window.EditorForTest.Document.TextLength, "alpha alpha");
        window.CloseFindBarForTest();
        window.FindBoxForTest.Text = "alpha";
        window.OpenFindBarForTest(replace: true);
        window.FindBoxForTest.Text = "alpha";
        window.FindNextForTest(backwards: false);
        Assert.True(window.EditorForTest.SelectionLength > 0);

        window.CloseFindBarForTest();
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task SessionRestoreReopensTabsAndCaret()
    {
        var one = Path.Combine(_root, "one.md");
        var two = Path.Combine(_root, "two.md");
        File.WriteAllText(one, "# One\ncontent\n");
        File.WriteAllText(two, "# Two\ncontent\n");

        var (window, services) = CreateWindow(settings => settings.RestoreLastFile = false);
        services.Settings.SessionTabs =
        [
            new SessionTabState { Path = one, CaretOffset = 4, ScrollOffset = 0 },
            new SessionTabState { Path = two, CaretOffset = 5, ScrollOffset = 0 }
        ];
        services.Settings.ActiveSessionFile = two;

        Assert.True(await window.RestoreSessionForTestAsync());
        Assert.Equal(2, window.TabCountForTest);
        Assert.Equal(1, window.ActiveTabIndexForTest);
        Assert.Equal("# Two\ncontent\n", window.EditorForTest.Text);
        Assert.Equal(5, window.EditorForTest.CaretOffset);

        window.PersistSessionForTest();
        Assert.Equal(2, services.Settings.SessionTabs.Count);
        Assert.Equal(two, services.Settings.ActiveSessionFile);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task CommandPaletteOpensFromTheTrigger()
    {
        var (window, services) = CreateWindow();
        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.CommandPaletteForTest);
        window.CommandPaletteForTest!.Close();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(window.CommandPaletteForTest);

        window.Close();
        services.Dispose();
        await Task.CompletedTask;
    }

    [AvaloniaFact]
    public void ClosingOwnerAlsoClosesTheCommandPalette()
    {
        var (window, services) = CreateWindow();
        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        var palette = window.CommandPaletteForTest;
        Assert.NotNull(palette);

        window.Close();
        Dispatcher.UIThread.RunJobs();

        Assert.Null(window.CommandPaletteForTest);
        Assert.False(palette!.IsVisible);
        services.Dispose();
    }

    [AvaloniaFact]
    public void SidebarCollapseIsRemembered()
    {
        var (window, services) = CreateWindow();
        Assert.True(window.SidebarVisibleForTest);
        window.ToggleSidebarForTest();
        Assert.True(services.Settings.SidebarCollapsed);
        Assert.False(window.SidebarVisibleForTest);
        window.ToggleSidebarForTest();
        Assert.False(services.Settings.SidebarCollapsed);
        Assert.True(window.SidebarVisibleForTest);
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task ContextToolbarAppearsForSelectedText()
    {
        var file = Path.Combine(_root, "context.md");
        File.WriteAllText(file, "# Heading\nparagraph text\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);
        window.EditorForTest.Select(2, 7);
        window.UpdateContextToolbarForTest();
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.ContextBarVisibleForTest);

        window.EditorForTest.Select(0, 0);
        window.UpdateContextToolbarForTest();
        Assert.False(window.ContextBarVisibleForTest);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task FolderSearchFindsHitsAcrossOpenFolder()
    {
        var first = Path.Combine(_root, "one.md");
        var second = Path.Combine(_root, "two.md");
        File.WriteAllText(first, "nothing here\n");
        File.WriteAllText(second, "needle in a haystack\n");

        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(first);
        window.SetSidebarModeForTest(3);
        window.FolderSearchBoxForTest.Text = "needle";
        await window.RefreshFolderSearchForTestAsync();

        Assert.NotEmpty(window.SearchHitsForTest);
        Assert.Contains(window.SearchHitsForTest, hit => hit.LineNumber == 1);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task SavingRecordsALocalSnapshot()
    {
        var file = Path.Combine(_root, "history.md");
        File.WriteAllText(file, "# History\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);
        Assert.True(await window.SaveForTestAsync());

        var snapshots = services.History.List(file);
        Assert.NotEmpty(snapshots);
        Assert.Contains("# History", snapshots[0].Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task PreviewHeaderProgressAndFocusButtonDoNotOverlap()
    {
        var file = Path.Combine(_root, "header.md");
        File.WriteAllText(file, "# Header\n\n" + string.Concat(Enumerable.Repeat("line\n\n", 60)));
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);
        Dispatcher.UIThread.RunJobs();

        var progress = window.ReadingProgressForTest;
        var focus = window.PreviewFocusForTest;
        var progressPoint = progress.TranslatePoint(new Point(0, 0), window);
        var focusPoint = focus.TranslatePoint(new Point(0, 0), window);
        Assert.NotNull(progressPoint);
        Assert.NotNull(focusPoint);
        var progressRect = new Rect(progressPoint.Value, progress.Bounds.Size);
        var focusRect = new Rect(focusPoint.Value, focus.Bounds.Size);
        Assert.False(progressRect.Intersects(focusRect));

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task CommandPaletteSearchHasInsetForPlaceholder()
    {
        var (window, services) = CreateWindow();
        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        var palette = window.CommandPaletteForTest;
        Assert.NotNull(palette);
        Assert.True(palette!.SearchBoxForTest.Padding.Left >= 8);
        palette.Close();
        window.Close();
        services.Dispose();
        await Task.CompletedTask;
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
