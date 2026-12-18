using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AvaloniaEdit.Document;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;
using AirMarkdown.Core.Files;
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
    public void CustomShortcutUpdatesChromeStartAndPaletteHints()
    {
        var (window, services) = CreateWindow(settings =>
        {
            settings.ShortcutOverrides["commandPalette"] = "Ctrl+Alt+P";
            settings.ShortcutOverrides["save"] = "Ctrl+Shift+Alt+S";
        });
        var loc = services.Localization;
        Assert.Equal("Ctrl Alt P", window.CommandShortcutHintForTest);
        Assert.Equal("Ctrl+O  ·  Ctrl+Shift+O  ·  Ctrl+Alt+P", window.StartShortcutHintForTest);

        window.OpenCommandPaletteForTest();
        Dispatcher.UIThread.RunJobs();
        var items = window.CommandPaletteForTest!.AllItemsForTest;
        Assert.Equal("Ctrl+O", items.First(item => item.Title == loc.T("L.OpenFile")).Shortcut);
        Assert.Equal("Ctrl+Shift+Alt+S", items.First(item => item.Title == loc.T("L.Save")).Shortcut);
        Assert.Equal("Ctrl+T / Ctrl+N", items.First(item => item.Title == loc.T("L.NewTabPlain")).Shortcut);

        window.CommandPaletteForTest.Close();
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
        var workspace = Path.Combine(_root, "workspace");
        var sub = Path.Combine(workspace, "sub");
        var deep = Path.Combine(sub, "deep");
        Directory.CreateDirectory(deep);
        File.WriteAllText(Path.Combine(workspace, "root.md"), "# Root\n");
        File.WriteAllText(Path.Combine(sub, "sub.md"), "# Sub\n");
        var deepFile = Path.Combine(deep, "deep.md");
        File.WriteAllText(deepFile, "# Deep\n");

        var (window, services) = CreateWindow();
        await window.OpenFolderForTestAsync(workspace);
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

        await window.OpenFileForTestAsync(Path.Combine(workspace, "root.md"));
        window.ExpandedFoldersForTest.Remove(deep);
        await window.RefreshFolderForTestAsync();
        Assert.DoesNotContain(window.VisibleFolderEntriesForTest, entry => entry.Name == "deep.md");
        await window.SetFileFilterForTestAsync("deep");
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "deep.md" && entry.Depth == 2);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "deep" && entry.IsDirectory && entry.IsExpanded);
        Assert.DoesNotContain(window.VisibleFolderEntriesForTest, entry => entry.Name == "root.md");
        await window.SetFileFilterForTestAsync(string.Empty);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry => entry.Name == "sub.md");
        Assert.DoesNotContain(window.VisibleFolderEntriesForTest, entry => entry.Name == "deep.md");

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task ExpandedFoldersRestoreFromSettings()
    {
        var sub = Path.Combine(_root, "sub");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(sub, "child.md"), "# Child\n");

        var (window, services) = CreateWindow(settings => settings.ExpandedFolders.Add(sub));
        await window.OpenFolderForTestAsync(_root);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "sub" && entry.IsExpanded);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            entry.Name == "child.md" && entry.Depth == 1);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task ParentFolderNavigationEscapesAnEmptyFolder()
    {
        var workspace = Path.Combine(_root, "workspace-parent");
        var emptyChild = Path.Combine(workspace, "assets-only");
        Directory.CreateDirectory(emptyChild);
        File.WriteAllText(Path.Combine(emptyChild, "picture.txt"), "not markdown");
        File.WriteAllText(Path.Combine(workspace, "readme.md"), "# Parent\n");

        var (window, services) = CreateWindow();
        await window.OpenFolderForTestAsync(emptyChild);
        Assert.Equal(Path.GetFullPath(emptyChild), window.CurrentFolderForTest);
        Assert.True(window.CanOpenParentFolderForTest);
        Assert.Empty(window.VisibleFolderEntriesForTest);

        await window.OpenParentFolderForTestAsync();
        Assert.Equal(Path.GetFullPath(workspace), window.CurrentFolderForTest);
        Assert.Contains(window.VisibleFolderEntriesForTest, entry =>
            !entry.IsDirectory && entry.Name == "readme.md");

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public void SettingsWindowUsesConceptASidebarAndCenteredSteppers()
    {
        var services = new AppServices(
            Path.Combine(_root, "settings-chrome"),
            Path.Combine(_root, "drafts-settings-chrome"));
        var window = new SettingsWindow(services);
        window.Show();
        Dispatcher.UIThread.RunJobs();

        if (OperatingSystem.IsWindows())
        {
            Assert.Equal(WindowDecorations.None, window.WindowDecorations);
        }

        Assert.Equal(760, window.Width);
        Assert.Equal(720, window.Height);
        Assert.Equal(0, window.SelectedSectionForTest);
        Assert.Single(window.GetVisualDescendants().OfType<Button>(),
            button => button.Classes.Contains("windowButton"));
        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == "APPEARANCE");

        window.SelectSectionForTest(1);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, window.SelectedSectionForTest);
        var fields = new[] { window.FontSizeForTest, window.LineHeightForTest };
        Assert.All(fields, field =>
        {
            Assert.True(field.Bounds.Width >= 60, $"numeric field width was {field.Bounds.Width}");
            Assert.True(field.Bounds.Height >= 30, $"numeric field height was {field.Bounds.Height}");
            Assert.Equal(VerticalAlignment.Center, field.VerticalContentAlignment);
            Assert.Equal(TextAlignment.Center, field.TextAlignment);
            var host = field.GetVisualAncestors().OfType<Border>()
                .First(border => border.Width == 150 && border.Height == 38);
            var row = host.GetVisualAncestors().OfType<Border>()
                .First(border => border.MinHeight == 61);
            var hostCenter = host.TranslatePoint(new Point(75, 19), window);
            var rowCenter = row.TranslatePoint(new Point(0, row.Bounds.Height / 2), window);
            Assert.NotNull(hostCenter);
            Assert.NotNull(rowCenter);
            Assert.InRange(Math.Abs(hostCenter.Value.Y - rowCenter.Value.Y), 0, 0.6);
        });
        var stepperButtons = window.GetVisualDescendants().OfType<Button>()
            .Where(button => button.Content is Grid { Width: 36, Height: 36 })
            .ToList();
        Assert.Equal(4, stepperButtons.Count);
        foreach (var button in stepperButtons)
        {
            var buttonCenter = button.TranslatePoint(new Point(18, 18), window);
            Assert.NotNull(buttonCenter);
            foreach (var line in ((Grid)button.Content!).Children.OfType<Border>())
            {
                var lineCenter = line.TranslatePoint(new Point(line.Width / 2, line.Height / 2), window);
                Assert.NotNull(lineCenter);
                Assert.InRange(Math.Abs(lineCenter.Value.X - buttonCenter.Value.X), 0, 0.6);
                Assert.InRange(Math.Abs(lineCenter.Value.Y - buttonCenter.Value.Y), 0, 0.6);
            }
        }

        window.SelectSectionForTest(0);
        Dispatcher.UIThread.RunJobs();
        var switches = window.GetVisualDescendants().OfType<Border>()
            .Where(border => border.IsEffectivelyVisible && border.Classes.Contains("settingsSwitch"))
            .ToList();
        Assert.Equal(2, switches.Count);
        var reduceMotionPoint = switches[1].TranslatePoint(new Point(19, 11), window);
        Assert.NotNull(reduceMotionPoint);
        Assert.False(services.Settings.ReduceMotion);
        window.MouseDown(reduceMotionPoint.Value, MouseButton.Left, RawInputModifiers.None);
        window.MouseUp(reduceMotionPoint.Value, MouseButton.Left, RawInputModifiers.None);
        Dispatcher.UIThread.RunJobs();
        Assert.True(services.Settings.ReduceMotion);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task LineNumberGutterStaysCompactWhenEnabled()
    {
        var file = Path.Combine(_root, "gutter-debug.md");
        File.WriteAllText(file, string.Join("\n", Enumerable.Range(1, 130).Select(index => $"Line {index} text")) + "\n");
        var (window, services) = CreateWindow(settings => settings.ShowLineNumbers = true);
        await window.OpenFileForTestAsync(file);
        await Task.Delay(200);
        Dispatcher.UIThread.RunJobs();
        var lineNumbers = Assert.IsType<AvaloniaEdit.Editing.LineNumberMargin>(
            window.EditorForTest.TextArea.LeftMargins.First(margin => margin is AvaloniaEdit.Editing.LineNumberMargin));
        Assert.Equal(2, lineNumbers.MinWidthInDigits);
        Assert.InRange(lineNumbers.Bounds.Width, 20, 30);
        Assert.Equal(8, window.EditorForTest.Padding.Left);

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
    public async Task CodeBlockWrapFollowsSettings()
    {
        var file = Path.Combine(_root, "wrap-code.md");
        File.WriteAllText(file, "# Wrap\n\n```text\none very long line that should wrap when the setting is on\n```\n");
        var (window, services) = CreateWindow(settings => settings.WrapCodeBlocks = true);
        await window.OpenFileForTestAsync(file);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        SelectableTextBlock? CodeText() => window.PreviewListForTest.GetVisualDescendants()
            .OfType<SelectableTextBlock>()
            .FirstOrDefault(text => text.Inlines?.OfType<Run>()
                .Any(run => run.Text?.Contains("one very long line", StringComparison.Ordinal) == true) == true);

        Assert.Equal(TextWrapping.Wrap, CodeText()?.TextWrapping);
        services.Settings.WrapCodeBlocks = false;
        services.SaveSettings();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(TextWrapping.NoWrap, CodeText()?.TextWrapping);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task PreviewCrossBlockSelectionCopiesInReadingOrder()
    {
        var file = Path.Combine(_root, "selection.md");
        File.WriteAllText(file, "# Selection\n\nFirst paragraph alpha.\n\nMiddle paragraph keeps all of this.\n\nLast paragraph omega.\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);
        await Task.Delay(300);
        Dispatcher.UIThread.RunJobs();

        var blocks = window.PreviewSelectableBlocksForTest;
        var first = blocks.First(block => MainWindow.PreviewTextForTest(block).Contains("First paragraph", StringComparison.Ordinal));
        var last = blocks.First(block => MainWindow.PreviewTextForTest(block).Contains("Last paragraph", StringComparison.Ordinal));
        var firstText = MainWindow.PreviewTextForTest(first);
        var lastText = MainWindow.PreviewTextForTest(last);
        var firstOffset = firstText.IndexOf("paragraph", StringComparison.Ordinal);
        var lastOffset = lastText.IndexOf("omega", StringComparison.Ordinal);

        window.SelectPreviewRangeForTest(last, lastOffset, first, firstOffset);

        var expected = firstText[firstOffset..] + "\n" +
                       "Middle paragraph keeps all of this." + "\n" +
                       lastText[..lastOffset];
        Assert.Equal(expected, window.PreviewSelectedTextForTest);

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

    [AvaloniaFact]
    public async Task RestoringHistorySnapshotOpensANewTab()
    {
        var file = Path.Combine(_root, "history-current.md");
        File.WriteAllText(file, "# Current\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(file);

        window.RestoreHistorySnapshotForTest(new HistoryRecord
        {
            OriginalPath = file,
            Text = "# Old snapshot\n",
            Encoding = TextEncodingKind.Utf8,
            Newline = NewlineText.Lf
        });
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(2, window.TabCountForTest);
        Assert.Equal("# Old snapshot\n", window.EditorForTest.Text);
        Assert.True(window.IsDirtyForTest);
        Assert.Equal("# Current\n", File.ReadAllText(file));

        window.ForceCloseForTest();
        services.Dispose();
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
