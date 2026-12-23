using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class MoreMenuTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "AirMarkdownTests",
        Guid.NewGuid().ToString("N"));

    public MoreMenuTests() => Directory.CreateDirectory(_root);

    [AvaloniaFact]
    public async Task MoreMenuReplacesTopBarButtonsAndShowsIconifiedSections()
    {
        var (window, services) = CreateWindow();
        var loc = services.Localization;
        var topBarNames = window.GetVisualDescendants()
            .OfType<Button>()
            .Select(button => AutomationProperties.GetName(button) ?? string.Empty)
            .ToArray();

        Assert.DoesNotContain(loc.T("L.ExportHtml"), topBarNames);
        Assert.DoesNotContain(loc.T("L.Theme"), topBarNames);
        Assert.Contains(loc.T("L.More"), topBarNames);

        var border = await OpenMoreAsync(window);
        var panel = MenuStack(border);
        var visibleButtons = VisibleMenuButtons(panel).ToArray();
        var labels = visibleButtons.Select(ButtonLabel).ToArray();
        string[] expected =
        [
            loc.T("L.ExportHtml"),
            loc.T("L.Print"),
            loc.T("L.LocalHistory"),
            loc.T("L.Language"),
            loc.T("L.Theme"),
            loc.T("L.Settings"),
            loc.T("L.Shortcuts"),
            loc.T("L.About"),
            loc.T("L.GitHub")
        ];

        Assert.Equal(expected, labels);
        Assert.All(visibleButtons, button =>
        {
            var iconBox = Assert.IsType<Border>(((Grid)button.Content!).Children[0]);
            var viewbox = Assert.IsType<Viewbox>(iconBox.Child);
            Assert.Equal(Stretch.Uniform, viewbox.Stretch);
            var canvas = Assert.IsType<Canvas>(viewbox.Child);
            var glyph = Assert.Single(canvas.Children.OfType<Avalonia.Controls.Shapes.Path>());
            Assert.NotNull(glyph.Stroke);
            Assert.NotNull(glyph.Data);
            Assert.Equal(Stretch.Uniform, glyph.Stretch);
            Assert.True(canvas.Width > glyph.Width);
            Assert.True(canvas.Height > glyph.Height);
        });
        Assert.All(
            visibleButtons.SelectMany(IconGlyphPaths),
            icon => Assert.NotNull(icon.Stroke));
        Assert.Equal(2, panel.Children.OfType<Border>().Count(divider => divider.Height == 1));
        var visibleText = panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(text => text.IsEffectivelyVisible)
            .Select(text => text.Text)
            .ToArray();
        var buttonTexts = visibleButtons
            .SelectMany(button => ((Grid)button.Content!).Children.OfType<TextBlock>())
            .Select(text => text.Text)
            .ToArray();
        Assert.Contains(loc.T("L.More"), visibleText);
        Assert.Contains(loc.T("L.MoreSubtitle"), visibleText);
        Assert.Contains(loc.T("L.ThemeLight"), buttonTexts);
        Assert.Contains(loc.T("L.LanguageChinese"), buttonTexts);

        var printButton = visibleButtons.Single(button => ButtonLabel(button) == loc.T("L.Print"));
        Assert.Contains(
            ((Grid)printButton.Content!).Children.OfType<TextBlock>(),
            text => text.Text == ShortcutCatalog.PrimaryHintFor(services.Settings, "print"));
        var languageButton = visibleButtons.Single(button => ButtonLabel(button) == loc.T("L.Language"));
        Assert.Equal(2, IconGlyphPaths(languageButton).Count());

        Capture(window, "more-menu.png");
        await CaptureMenuAsync(window, border, "more-menu-popup.png", stage => AssertMenuLayout(stage, border));
        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task AppearanceSubmenusChooseThemeAndLanguage()
    {
        var (window, services) = CreateWindow();
        var loc = services.Localization;

        var border = await OpenMoreAsync(window);
        var themeButton = VisibleMenuButtons(MenuStack(border))
            .Single(button => ButtonLabel(button) == loc.T("L.Theme"));
        themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();
        await CaptureMenuAsync(window, border, "more-menu-theme-expanded.png");

        border = await OpenMoreAsync(window);
        themeButton = VisibleMenuButtons(MenuStack(border))
            .Single(button => ButtonLabel(button) == loc.T("L.Theme"));
        themeButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();
        var darkButton = VisibleMenuButtons(MenuStack(border))
            .Single(button => ButtonLabel(button) == loc.T("L.ThemeDark"));
        darkButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();

        Assert.True(services.Theme.IsDark);
        Assert.Null(window.OpenMenuForTest);

        border = await OpenMoreAsync(window);
        var languageButton = VisibleMenuButtons(MenuStack(border))
            .Single(button => ButtonLabel(button) == loc.T("L.Language"));
        languageButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();
        var englishButton = VisibleMenuButtons(MenuStack(border))
            .Single(button => ButtonLabel(button) == loc.T("L.LanguageEnglish"));
        englishButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(LocalizationService.English, services.Localization.Language);
        Assert.Null(window.OpenMenuForTest);
        border = await OpenMoreAsync(window);
        var englishLabels = VisibleMenuButtons(MenuStack(border)).Select(ButtonLabel).ToArray();
        Assert.Contains(loc.T("L.Settings"), englishLabels);
        Assert.Contains(loc.T("L.Theme"), englishLabels);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task MoreMenuScrollsInsideAMinimumHeightWindow()
    {
        var (window, services) = CreateWindow(width: 720, height: 480);

        var border = await OpenMoreAsync(window);
        var scroll = Assert.IsType<ScrollViewer>(border.Child);
        Assert.True(scroll.MaxHeight > 0);
        Assert.True(scroll.MaxHeight < 480);
        Assert.True(scroll.Bounds.Height <= scroll.MaxHeight + 1);
        Assert.IsType<StackPanel>(scroll.Content);
        Capture(window, "more-menu-compact.png");
        await CaptureMenuAsync(window, border, "more-menu-compact-popup.png");

        window.Close();
        services.Dispose();
    }

    private (MainWindow Window, AppServices Services) CreateWindow(double width = 1200, double height = 800)
    {
        var services = new AppServices(
            Path.Combine(_root, "settings-" + Guid.NewGuid().ToString("N")),
            Path.Combine(_root, "drafts-" + Guid.NewGuid().ToString("N")));
        services.SetLanguage(LocalizationService.ChineseSimplified);
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = width,
            Height = height
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, services);
    }

    private static async Task<Border> OpenMoreAsync(MainWindow window)
    {
        window.MoreButtonForTest.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();
        var popup = window.OpenMenuForTest;
        Assert.NotNull(popup);
        return Assert.IsType<Border>(popup!.Child);
    }

    private static StackPanel MenuStack(Border border)
    {
        var content = border.Child;
        if (content is ScrollViewer scroll)
        {
            content = scroll.Content as Control;
        }

        return Assert.IsType<StackPanel>(content);
    }

    private static IEnumerable<Button> VisibleMenuButtons(StackPanel panel) =>
        panel.GetVisualDescendants()
            .OfType<Button>()
            .Where(button => button.Classes.Contains("menuItem") &&
                             button.IsVisible &&
                             button.GetVisualAncestors().OfType<Visual>().All(visual => visual.IsVisible));

    private static string ButtonLabel(Button button) =>
        button.Content is Grid grid
            ? grid.Children.OfType<TextBlock>().First(text => Grid.GetColumn(text) == 1).Text ?? string.Empty
            : string.Empty;

    private static IEnumerable<Avalonia.Controls.Shapes.Path> IconGlyphPaths(Button button) =>
        ((Grid)button.Content!).Children.OfType<Border>()
            .Select(iconBox => iconBox.Child)
            .OfType<Viewbox>()
            .Select(viewbox => viewbox.Child)
            .OfType<Canvas>()
            .SelectMany(canvas => canvas.Children.OfType<Avalonia.Controls.Shapes.Path>());

    private static void Capture(TopLevel topLevel, string fileName)
    {
        var frame = topLevel.CaptureRenderedFrame();
        Assert.NotNull(frame);
        var output = Path.Combine(
            FindRepoRoot() ?? Path.GetTempPath(),
            "artifacts",
            "screenshots",
            fileName);
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using var stream = File.Create(output);
        frame.Save(stream, new PngBitmapEncoderOptions());
        Assert.True(new FileInfo(output).Length > 1000);
    }

    private static async Task CaptureMenuAsync(
        MainWindow window,
        Border border,
        string fileName,
        Action<Window>? verifyLayout = null)
    {
        var popup = window.OpenMenuForTest;
        if (popup is not null)
        {
            popup.Child = null;
            popup.Close();
        }

        var stage = new Window
        {
            SizeToContent = SizeToContent.WidthAndHeight,
            Content = border
        };
        stage.Show();
        await Task.Delay(80);
        Dispatcher.UIThread.RunJobs();
        verifyLayout?.Invoke(stage);
        Capture(stage, fileName);
        stage.Close();
    }

    private static void AssertMenuLayout(Window stage, Border border)
    {
        var panel = MenuStack(border);
        var buttons = VisibleMenuButtons(panel).ToArray();
        Assert.NotEmpty(buttons);

        double? labelLeft = null;
        double? iconLeft = null;
        foreach (var button in buttons)
        {
            var grid = (Grid)button.Content!;
            var iconBox = Assert.IsType<Border>(grid.Children[0]);
            var label = grid.Children.OfType<TextBlock>().First(text => Grid.GetColumn(text) == 1);
            var currentIconLeft = iconBox.TranslatePoint(new Point(0, 0), stage)!.Value.X;
            var currentLabelLeft = label.TranslatePoint(new Point(0, 0), stage)!.Value.X;
            if (labelLeft is null)
            {
                labelLeft = currentLabelLeft;
                iconLeft = currentIconLeft;
            }

            Assert.InRange(Math.Abs(currentLabelLeft - labelLeft.Value), 0, 0.1);
            Assert.InRange(Math.Abs(currentIconLeft - iconLeft!.Value), 0, 0.1);
            Assert.InRange(currentLabelLeft - (currentIconLeft + iconBox.Bounds.Width), 9.5, 12.0);

            var buttonCenter = button.TranslatePoint(new Point(0, button.Bounds.Height / 2), stage)!.Value.Y;
            var labelCenter = label.TranslatePoint(new Point(0, label.Bounds.Height / 2), stage)!.Value.Y;
            var iconCenter = iconBox.TranslatePoint(new Point(0, iconBox.Bounds.Height / 2), stage)!.Value.Y;
            Assert.InRange(Math.Abs(labelCenter - buttonCenter), 0, 0.5);
            Assert.InRange(Math.Abs(iconCenter - buttonCenter), 0, 0.5);
        }

        var header = Assert.IsType<Grid>(panel.Children[0]);
        var title = Assert.IsType<TextBlock>(header.Children[0]);
        var caption = Assert.IsType<TextBlock>(header.Children[1]);
        Assert.InRange(
            Math.Abs(title.TranslatePoint(new Point(0, 0), stage)!.Value.X - iconLeft!.Value),
            0,
            0.5);
        var printGrid = (Grid)buttons[1].Content!;
        var shortcut = printGrid.Children.OfType<TextBlock>().First(text => Grid.GetColumn(text) == 2);
        var shortcutRight = shortcut.TranslatePoint(new Point(shortcut.Bounds.Width, 0), stage)!.Value.X;
        var captionRight = caption.TranslatePoint(new Point(caption.Bounds.Width, 0), stage)!.Value.X;
        Assert.InRange(Math.Abs(shortcutRight - captionRight), 0, 0.5);
    }

    private static string? FindRepoRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "AirMarkdown.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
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
