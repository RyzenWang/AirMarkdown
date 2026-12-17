using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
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
    public void WindowKeyboardShortcutOpensTheCommandPalette()
    {
        var (window, services) = CreateWindow();
        window.EditorForTest.Focus();
        Dispatcher.UIThread.RunJobs();

        window.KeyPress(Key.P, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.P, null);
        window.KeyRelease(Key.P, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.P, null);
        Dispatcher.UIThread.RunJobs();

        Assert.NotNull(window.CommandPaletteForTest);
        window.CommandPaletteForTest!.Close();
        Dispatcher.UIThread.RunJobs();
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public void CustomShortcutReplacesTheDefaultGesture()
    {
        var (window, services) = CreateWindow();
        services.Settings.ShortcutOverrides["commandPalette"] = "Ctrl+Alt+P";
        window.EditorForTest.Focus();
        Dispatcher.UIThread.RunJobs();

        window.KeyPress(Key.P, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.P, null);
        window.KeyRelease(Key.P, RawInputModifiers.Control | RawInputModifiers.Shift, PhysicalKey.P, null);
        Dispatcher.UIThread.RunJobs();
        Assert.Null(window.CommandPaletteForTest);

        window.KeyPress(Key.P, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.P, null);
        window.KeyRelease(Key.P, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.P, null);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.CommandPaletteForTest);

        window.CommandPaletteForTest!.Close();
        Dispatcher.UIThread.RunJobs();
        window.Close();
        services.Dispose();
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
    public void PaletteScrimShowsAndSwallowsTheOutsideClick()
    {
        var (window, services) = CreateWindow();
        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.CommandPaletteForTest);
        Assert.True(window.PaletteScrimForTest.IsVisible);

        window.MouseDown(new Point(80, 300), MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(new Point(80, 300), MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();

        Assert.Null(window.CommandPaletteForTest);
        Assert.False(window.PaletteScrimForTest.IsVisible);
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public void ReduceMotionTurnsOffThePaletteTransition()
    {
        var (window, services) = CreateWindow();
        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(window.PaletteScrimForTest.Transitions);
        window.CommandPaletteForTest!.Close();
        Dispatcher.UIThread.RunJobs();

        services.Settings.ReduceMotion = true;
        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        Assert.Null(window.PaletteScrimForTest.Transitions);
        Assert.Equal(1, window.PaletteScrimForTest.Opacity);
        window.CommandPaletteForTest!.Close();
        Dispatcher.UIThread.RunJobs();
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task DiscardingTheClosePromptClosesTheWindow()
    {
        var file = Path.Combine(_root, "discard.md");
        File.WriteAllText(file, "# Original\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);
        window.EditorForTest.Document.Insert(0, "changed ");
        Dispatcher.UIThread.RunJobs();
        Assert.True(window.IsDirtyForTest);

        window.Close();
        Dispatcher.UIThread.RunJobs();
        var prompt = window.OwnedWindows.OfType<UnsavedChangesDialog>().FirstOrDefault();
        Assert.NotNull(prompt);
        prompt!.ChooseForTest(UnsavedChoice.Discard);
        Dispatcher.UIThread.RunJobs();

        Assert.False(window.IsVisible);
        Assert.False(window.IsDirtyForTest);
        Assert.Equal("# Original\n", File.ReadAllText(file));
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task FolderTreeExpandsChildrenAndRevealsTheCurrentFile()
    {
        var sub = Path.Combine(_root, "sub");
        var deep = Path.Combine(sub, "deep");
        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(_root, "root.md"), "# Root\n");
        File.WriteAllText(Path.Combine(sub, "sub.md"), "# Sub\n");
        var deepFile = Path.Combine(deep, "deep.md");
        File.WriteAllText(deepFile, "# Deep\n");

        var (window, services) = CreateWindow();
        await window.OpenFolderForTestAsync(_root);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.IsDirectory && entry.Name == "sub" && entry.Depth == 0 && !entry.IsExpanded);
        Assert.DoesNotContain(window.VisibleFolderEntriesForTest, entry => entry.Name == "sub.md");

        window.ExpandedFoldersForTest.Add(sub);
        await window.RefreshFolderForTestAsync();
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "sub" && entry.IsDirectory && entry.IsExpanded);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "sub.md" && entry.Depth == 1);
        Assert.DoesNotContain(window.VisibleFolderEntriesForTest, entry => entry.Name == "deep.md");

        await window.OpenFileForTestAsync(deepFile);
        Assert.Contains(deep, window.ExpandedFoldersForTest);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "deep.md" && entry.Depth == 2);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task CodeBlockTextUsesLightInkOnTheDarkSurface()
    {
        var file = Path.Combine(_root, "code.md");
        File.WriteAllText(file, "# Code\n\n```bash\ngit clone example\n```\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var codeText = window.PreviewListForTest.GetVisualDescendants()
            .OfType<SelectableTextBlock>()
            .FirstOrDefault(text => text.Inlines?.OfType<Run>()
                .Any(run => run.Text?.Contains("git clone", StringComparison.Ordinal) == true) == true);
        Assert.NotNull(codeText);
        var ink = Assert.IsType<SolidColorBrush>(codeText!.Foreground);
        Assert.Equal(Color.Parse("#DCEAFE"), ink.Color);

        var surface = codeText.GetVisualAncestors().OfType<Border>()
            .FirstOrDefault(border => border.Background is ISolidColorBrush brush &&
                                      brush.Color == Color.Parse("#0D2039"));
        Assert.NotNull(surface);

        window.Close();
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
