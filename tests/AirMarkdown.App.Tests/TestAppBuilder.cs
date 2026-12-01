using Avalonia;
using Avalonia.Headless;
using AirMarkdown.App;
using AirMarkdown.App.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace AirMarkdown.App.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false
            })
            .UseSkia()
            .UseHarfBuzz()
            .WithInterFont();
}
