using AirMarkdown.App.Services;
using Avalonia.Headless.XUnit;
using Xunit;

namespace AirMarkdown.App.Tests;

public sealed class ThemeTests
{
    [AvaloniaFact]
    public void OnlyLightAndDarkRemain()
    {
        var root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));
        var services = new AppServices(Path.Combine(root, "settings"), Path.Combine(root, "drafts"));
        try
        {
            services.SetTheme(ThemeService.DarkMode);
            Assert.Equal(ThemeService.DarkMode, services.Theme.Mode);
            Assert.True(services.Theme.IsDark);

            // Old settings may still say "System"; it must fall back to light, not follow the OS.
            services.SetTheme("System");
            Assert.Equal(ThemeService.LightMode, services.Theme.Mode);
            Assert.False(services.Theme.IsDark);
            Assert.Equal(ThemeService.LightMode, services.Settings.Theme);
        }
        finally
        {
            services.Dispose();
        }
    }
}
