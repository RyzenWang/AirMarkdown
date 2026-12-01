using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using AirMarkdown.App;
using AirMarkdown.App.Services;
using AppClass = AirMarkdown.App.App;

namespace AirMarkdown;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            CrashLog.Write("unhandled", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            CrashLog.Write("unobserved-task", e.Exception);
            e.SetObserved();
        };
        Dispatcher.UIThread.UnhandledException += (_, e) =>
            CrashLog.Write("dispatcher", e.Exception);

        var options = CommandLineOptions.Parse(args);
        StartupTrace.Mark("main");

        if (options.NeedsConsole)
        {
            ConsoleBridge.AttachToParent();
        }

        if (options.ShowVersion)
        {
            Console.Out.WriteLine("AirMarkdown " + AppServices.Version);
            Console.Out.Flush();
            return;
        }

        if (options.Benchmark == BenchmarkMode.Open)
        {
            Environment.ExitCode = BenchRunner.RunOpen(options.TargetPath);
            return;
        }

        using var services = new AppServices();
        AppClass.Services = services;
        StartupOptions.Current = options;
        services.Benchmark.Mode = options.Benchmark;

        var scope = services.SettingsStore.SettingsDirectory;
        SingleInstance? instance = null;
        if (options.Benchmark == BenchmarkMode.None && !options.IsHelpOnly)
        {
            instance = SingleInstance.Acquire(scope, paths =>
                Dispatcher.UIThread.Post(() => AppClass.Services?.ForwardPaths(paths)));
            if (instance is null)
            {
                var paths = options.TargetPath is null ? [] : new[] { options.TargetPath };
                if (SingleInstance.Forward(scope, paths))
                {
                    return;
                }
            }
        }

        using (instance)
        {
            StartupTrace.Mark("before-avalonia");
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnMainWindowClose);
        }
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder
            .Configure<AppClass>()
            .UsePlatformDetect()
            .WithInterFont();

        if (OperatingSystem.IsWindows() &&
            Environment.GetEnvironmentVariable("AIRMARKDOWN_GPU_RENDER") != "1")
        {
            // The software compositor starts faster on Windows and is enough for a text
            // editor. Set AIRMARKDOWN_GPU_RENDER=1 to try the GPU path.
            builder = builder.With(new Win32PlatformOptions
            {
                RenderingMode = [Win32RenderingMode.Software]
            });
        }

#if DEBUG
        builder = builder.LogToTrace();
#endif
        return builder;
    }
}
