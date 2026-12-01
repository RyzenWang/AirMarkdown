using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;

namespace AirMarkdown.App;

public partial class App : Application
{
    public static AppServices? Services { get; set; }

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            StartupTrace.Mark("framework-init");
            var services = Services ?? new AppServices();
            Services = services;
            services.AttachToApplication();
            StartupTrace.Mark("services-attached");
            services.Benchmark.Shutdown = code => desktop.Shutdown(code);

            var window = new MainWindow(services, StartupOptions.Current);
            StartupTrace.Mark("window-created");
            desktop.MainWindow = window;
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;
        }

        base.OnFrameworkInitializationCompleted();
    }
}
