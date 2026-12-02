using System.Diagnostics;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.App.Services;

/// <summary>
/// Process-wide services: one settings file, one language, one theme, one parser, one
/// draft directory. Windows own their document state.
/// </summary>
public sealed class AppServices : IDisposable
{
    private bool _disposed;

    public AppServices(string? settingsDirectory = null, string? draftsDirectory = null)
    {
        SettingsStore = new SettingsStore(settingsDirectory);
        Settings = SettingsStore.Load();
        Localization = new LocalizationService();
        Localization.Apply(Settings.Language);
        Theme = new ThemeService(Settings.Theme);
        Drafts = new DraftStore(draftsDirectory);
        Parser = new MarkdownParser();
        Benchmark = new BenchmarkRecorder();
        RemoteImages = new RemoteImageLoader();
    }

    public SettingsStore SettingsStore { get; }

    public AppSettings Settings { get; }

    public LocalizationService Localization { get; }

    public ThemeService Theme { get; }

    public DraftStore Drafts { get; }

    public MarkdownParser Parser { get; }

    public BenchmarkRecorder Benchmark { get; }

    public RemoteImageLoader RemoteImages { get; }

    public bool SaveSettingsOnDispose { get; set; } = true;

    public event EventHandler? SettingsChanged;

    public event EventHandler<IReadOnlyList<string>>? ForwardPathsRequested;

    public static string Version
    {
        get
        {
            var version = typeof(AppServices).Assembly.GetName().Version;
            return version is null ? "0.1.0" : $"{version.Major}.{version.Minor}.{version.Build}";
        }
    }

    public void AttachToApplication()
    {
        Localization.Apply(Settings.Language);
        Theme.AttachToApplication();
    }

    public void SaveSettings()
    {
        SettingsStore.Save(Settings);
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SetLanguage(string language)
    {
        Settings.Language = LocalizationService.Normalize(language);
        Localization.Apply(Settings.Language);
        SaveSettings();
    }

    public void SetTheme(string mode)
    {
        try
        {
            Settings.Theme = ThemeService.Normalize(mode);
            Theme.Set(Settings.Theme);
            SaveSettings();
        }
        catch (Exception exception)
        {
            // A theme change must never take the editor down.
            CrashLog.Write("set-theme", exception);
        }
    }

    public void ForwardPaths(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
        {
            ForwardPathsRequested?.Invoke(this, paths);
        }
    }

    public static void OpenExternalUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https" or "mailto"))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch
        {
            // Handing a link to the shell is best effort; the editor never uses a network stack.
        }
    }

    /// <summary>Hands a local file or folder to the shell (PDF, image, Office document).</summary>
    public static void OpenExternalPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || (!File.Exists(path) && !Directory.Exists(path)))
        {
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch
        {
            // Best effort, same as external URLs.
        }
    }

    public static void OpenFolderInShell(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        try
        {
            if (File.Exists(path))
            {
                path = Path.GetDirectoryName(path);
            }

            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
        }
        catch
        {
            // Best effort.
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (SaveSettingsOnDispose)
        {
            SaveSettings();
        }

        Theme.Dispose();
        Localization.Dispose();
        RemoteImages.Dispose();
    }
}
