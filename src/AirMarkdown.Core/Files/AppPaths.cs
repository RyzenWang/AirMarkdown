using System.Globalization;

namespace AirMarkdown.Core.Files;

/// <summary>
/// Platform folders for settings and drafts. One place, so a packaged build and a
/// portable run agree on where files live. Environment overrides exist for tests and
/// portable use.
/// </summary>
public static class AppPaths
{
    public static string SettingsDirectory { get; } = ResolveSettingsDirectory();

    public static string DraftsDirectory { get; } = ResolveDraftsDirectory();

    public static string HistoryDirectory { get; } = ResolveHistoryDirectory();

    public static string SettingsFile => Path.Combine(SettingsDirectory, "settings.json");

    public static string DefaultLanguage
    {
        get
        {
            var culture = CultureInfo.CurrentUICulture;
            return culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ||
                   culture.TwoLetterISOLanguageName.Equals("zh", StringComparison.OrdinalIgnoreCase)
                ? "zh-CN"
                : "en";
        }
    }

    private static string ResolveSettingsDirectory()
    {
        var overridden = Environment.GetEnvironmentVariable("AIRMARKDOWN_SETTINGS_DIR");
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return Path.GetFullPath(overridden);
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(HomeDirectory(), "Library", "Application Support", "AirMarkdown");
        }

        if (OperatingSystem.IsLinux())
        {
            var config = Environment.GetEnvironmentVariable("XDG_CONFIG_HOME");
            if (string.IsNullOrWhiteSpace(config))
            {
                config = Path.Combine(HomeDirectory(), ".config");
            }

            return Path.Combine(Path.GetFullPath(config), "airmarkdown");
        }

        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(roaming))
        {
            roaming = Path.Combine(HomeDirectory(), "AppData", "Roaming");
        }

        return Path.Combine(roaming, "AirMarkdown");
    }

    private static string ResolveDraftsDirectory()
    {
        var overridden = Environment.GetEnvironmentVariable("AIRMARKDOWN_DRAFTS_DIR");
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return Path.GetFullPath(overridden);
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(HomeDirectory(), "Library", "Application Support", "AirMarkdown", "drafts");
        }

        if (OperatingSystem.IsLinux())
        {
            var cache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            if (string.IsNullOrWhiteSpace(cache))
            {
                cache = Path.Combine(HomeDirectory(), ".cache");
            }

            return Path.Combine(Path.GetFullPath(cache), "airmarkdown", "drafts");
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            local = Path.Combine(HomeDirectory(), "AppData", "Local");
        }

        return Path.Combine(local, "AirMarkdown", "drafts");
    }

    private static string ResolveHistoryDirectory()
    {
        var overridden = Environment.GetEnvironmentVariable("AIRMARKDOWN_HISTORY_DIR");
        if (!string.IsNullOrWhiteSpace(overridden))
        {
            return Path.GetFullPath(overridden);
        }

        if (OperatingSystem.IsMacOS())
        {
            return Path.Combine(HomeDirectory(), "Library", "Application Support", "AirMarkdown", "history");
        }

        if (OperatingSystem.IsLinux())
        {
            var cache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
            if (string.IsNullOrWhiteSpace(cache))
            {
                cache = Path.Combine(HomeDirectory(), ".cache");
            }

            return Path.Combine(Path.GetFullPath(cache), "airmarkdown", "history");
        }

        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(local))
        {
            local = Path.Combine(HomeDirectory(), "AppData", "Local");
        }

        return Path.Combine(local, "AirMarkdown", "history");
    }

    private static string HomeDirectory() =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) is { Length: > 0 } home
            ? home
            : Path.GetTempPath();
}
