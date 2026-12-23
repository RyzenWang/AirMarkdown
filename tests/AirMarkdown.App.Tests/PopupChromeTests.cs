using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class PopupChromeTests : IDisposable
{
    private readonly string _root = Path.Combine(
        Path.GetTempPath(),
        "AirMarkdownTests",
        "popup-chrome-" + Guid.NewGuid().ToString("N"));

    public PopupChromeTests() => Directory.CreateDirectory(_root);

    [AvaloniaFact]
    public void CommandPaletteRequestsATransparentWindowSurface()
    {
        var (window, services) = CreateWindow();
        try
        {
            window.OpenCommandPaletteForTest();
            Dispatcher.UIThread.RunJobs();
            var palette = Assert.IsType<CommandPaletteWindow>(window.CommandPaletteForTest);

            Assert.Contains(WindowTransparencyLevel.Transparent, palette.TransparencyLevelHint);
            Assert.True(IsTransparent(palette.Background));
            palette.Close();
        }
        finally
        {
            window.Close();
            services.Dispose();
        }
    }

    [AvaloniaFact]
    public void PopupChromeMakesTheHostTransparent()
    {
        var host = new Window();
        try
        {
            PopupChrome.Apply(host);
            Assert.Contains(WindowTransparencyLevel.Transparent, host.TransparencyLevelHint);
            Assert.True(IsTransparent(host.Background));
        }
        finally
        {
            host.Close();
        }
    }

    [AvaloniaFact]
    public async Task PopupChromeLeavesAnOverlayOwnerAlone()
    {
        var (window, services) = CreateWindow();
        try
        {
            window.MoreButtonForTest.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Delay(80);
            Dispatcher.UIThread.RunJobs();
            var popup = Assert.IsType<Popup>(window.OpenMenuForTest);
            var originalHint = window.TransparencyLevelHint;

            // Headless hosts this popup in an overlay inside the owner. Applying chrome there
            // would make the main window transparent, so only a native PopupRoot may be changed.
            PopupChrome.ApplyToNativePopup(popup);
            Assert.Equal(originalHint, window.TransparencyLevelHint);
            Assert.False(IsTransparent(window.Background));
            popup.Close();
        }
        finally
        {
            window.Close();
            services.Dispose();
        }
    }

    private (MainWindow Window, AppServices Services) CreateWindow()
    {
        var services = new AppServices(
            Path.Combine(_root, "settings"),
            Path.Combine(_root, "drafts"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1200,
            Height = 800
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, services);
    }

    private static bool IsTransparent(IBrush? brush) =>
        brush is ISolidColorBrush solid && solid.Color.A == 0;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Best effort cleanup for the temporary test settings.
        }
    }
}
