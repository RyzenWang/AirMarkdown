namespace AirMarkdown.Core.Settings;

/// <summary>
/// Everything AirMarkdown remembers between runs. Defaults are what a first launch
/// should have; <see cref="Normalize"/> repairs a hand-edited or older file.
/// </summary>
public sealed class AppSettings
{
    public const int RecentFilesLimit = 10;

    public string Language { get; set; } = Files.AppPaths.DefaultLanguage;

    /// <summary>"Light" or "Dark". Older settings may still say "System"; Normalize maps that to Light.</summary>
    public string Theme { get; set; } = "Light";

    public double EditorFontSize { get; set; } = 13;

    public bool ShowLineNumbers { get; set; }

    public bool WordWrap { get; set; } = true;

    /// <summary>Embed every local image in the exported HTML, regardless of size.</summary>
    public bool EmbedExportImages { get; set; }

    /// <summary>Share of the split view used by the editor, 0.25-0.75.</summary>
    public double SplitRatio { get; set; } = 0.5;

    public string? LastFolder { get; set; }

    public string? LastFile { get; set; }

    public bool RestoreLastFile { get; set; } = true;

    /// <summary>Newest first. Paths only; no file contents are stored here.</summary>
    public List<string> RecentFiles { get; set; } = [];

    public double WindowWidth { get; set; } = 1200;

    public double WindowHeight { get; set; } = 800;

    public bool WindowMaximized { get; set; }

    public AppSettings Normalize()
    {
        Language = string.Equals(Language, "zh-CN", StringComparison.OrdinalIgnoreCase) ||
                   (Language?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ?? false)
            ? "zh-CN"
            : "en";

        Theme = Theme switch
        {
            "Dark" => "Dark",
            _ => "Light"
        };

        EditorFontSize = Math.Clamp(double.IsFinite(EditorFontSize) ? EditorFontSize : 13, 9, 36);
        SplitRatio = Math.Clamp(double.IsFinite(SplitRatio) ? SplitRatio : 0.5, 0.25, 0.75);
        WindowWidth = Math.Clamp(double.IsFinite(WindowWidth) ? WindowWidth : 1200, 640, 10000);
        WindowHeight = Math.Clamp(double.IsFinite(WindowHeight) ? WindowHeight : 800, 480, 10000);

        LastFile = string.IsNullOrWhiteSpace(LastFile) ? null : LastFile.Trim();
        LastFolder = string.IsNullOrWhiteSpace(LastFolder) ? null : LastFolder.Trim();

        var recent = new List<string>(RecentFilesLimit);
        foreach (var file in RecentFiles ?? [])
        {
            if (string.IsNullOrWhiteSpace(file))
            {
                continue;
            }

            var path = file.Trim();
            if (recent.Any(existing => string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            recent.Add(path);
            if (recent.Count == RecentFilesLimit)
            {
                break;
            }
        }

        RecentFiles = recent;
        return this;
    }

    /// <summary>Records a file at the top of the recent list. Returns true when it moved.</summary>
    public bool RememberFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        var fullPath = Path.GetFullPath(path.Trim());
        if (RecentFiles.Count > 0 &&
            string.Equals(RecentFiles[0], fullPath, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        RecentFiles.RemoveAll(entry => string.Equals(entry, fullPath, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, fullPath);
        if (RecentFiles.Count > RecentFilesLimit)
        {
            RecentFiles.RemoveRange(RecentFilesLimit, RecentFiles.Count - RecentFilesLimit);
        }

        return true;
    }

    public bool ForgetFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return RecentFiles.RemoveAll(entry =>
            string.Equals(entry, path, StringComparison.OrdinalIgnoreCase)) > 0;
    }

    public bool RememberFolder(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        LastFolder = Path.GetFullPath(path.Trim());
        return true;
    }
}
