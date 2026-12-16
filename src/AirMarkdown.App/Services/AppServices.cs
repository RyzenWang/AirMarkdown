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
    private readonly object _settingsSaveGate = new();
    private byte[]? _pendingSettingsBytes;
    private bool _settingsSaveRunning;
    private Task _settingsSaveTask = Task.CompletedTask;

    public AppServices(
        string? settingsDirectory = null,
        string? draftsDirectory = null,
        string? historyDirectory = null)
    {
        SettingsStore = new SettingsStore(settingsDirectory);
        Settings = SettingsStore.Load();
        Localization = new LocalizationService();
        Localization.Apply(Settings.Language);
        Theme = new ThemeService(Settings.Theme);
        Theme.SetHighContrast(Settings.HighContrast);
        Drafts = new DraftStore(draftsDirectory);
        History = new LocalHistory(
            historyDirectory ??
            (draftsDirectory is not null ? Path.Combine(draftsDirectory, "history") : null));
        Parser = new MarkdownParser();
        Benchmark = new BenchmarkRecorder();
        RemoteImages = new RemoteImageLoader();
        LocalImages = new LocalImageLoader();
    }

    public SettingsStore SettingsStore { get; }

    public AppSettings Settings { get; }

    public LocalizationService Localization { get; }

    public ThemeService Theme { get; }

    public DraftStore Drafts { get; }

    public LocalHistory History { get; }

    public MarkdownParser Parser { get; }

    public BenchmarkRecorder Benchmark { get; }

    public RemoteImageLoader RemoteImages { get; }

    public LocalImageLoader LocalImages { get; }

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
        SettingsChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            ScheduleSettingsWrite(SettingsStore.SerializeSnapshot(Settings));
        }
        catch
        {
            // Preferences must never keep the editor from working.
        }
    }

    /// <summary>
    /// Coalesces settings writes onto one background worker: dragging the splitter or
    /// opening files calls SaveSettings repeatedly, and only the latest snapshot matters.
    /// </summary>
    private void ScheduleSettingsWrite(byte[] bytes)
    {
        lock (_settingsSaveGate)
        {
            _pendingSettingsBytes = bytes;
            if (_settingsSaveRunning)
            {
                return;
            }

            _settingsSaveRunning = true;
            _settingsSaveTask = Task.Run(PumpSettingsWrites);
        }
    }

    private void PumpSettingsWrites()
    {
        while (true)
        {
            byte[]? bytes;
            lock (_settingsSaveGate)
            {
                bytes = _pendingSettingsBytes;
                _pendingSettingsBytes = null;
                if (bytes is null)
                {
                    _settingsSaveRunning = false;
                    return;
                }
            }

            SettingsStore.WriteSerialized(bytes);
        }
    }

    private void FlushSettingsWrites()
    {
        Task task;
        lock (_settingsSaveGate)
        {
            task = _settingsSaveTask;
        }

        try
        {
            task.Wait(TimeSpan.FromSeconds(2));
        }
        catch
        {
            // Best effort during shutdown.
        }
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

    public void SetHighContrast(bool enabled)
    {
        try
        {
            Settings.HighContrast = enabled;
            Theme.SetHighContrast(enabled);
            SaveSettings();
        }
        catch (Exception exception)
        {
            CrashLog.Write("set-high-contrast", exception);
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

        FlushSettingsWrites();
        Theme.Dispose();
        Localization.Dispose();
        RemoteImages.Dispose();
        LocalImages.Dispose();
    }
}
