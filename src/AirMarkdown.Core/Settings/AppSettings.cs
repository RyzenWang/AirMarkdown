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

    /// <summary>Wrap long lines inside preview code blocks instead of horizontal scrolling.</summary>
    public bool WrapCodeBlocks { get; set; }

    /// <summary>Embed every local image in the exported HTML, regardless of size.</summary>
    public bool EmbedExportImages { get; set; }

    /// <summary>Share of the split view used by the editor, 0.25-0.75.</summary>
    public double SplitRatio { get; set; } = 0.5;

    /// <summary>Width of the navigation sidebar in pixels.</summary>
    public double SidebarWidth { get; set; } = 236;

    public bool SidebarCollapsed { get; set; }

    /// <summary>Line-height multiplier for the editor (1.2-2.0).</summary>
    public double EditorLineHeight { get; set; } = 1.55;

    public bool ShowContextToolbar { get; set; } = true;

    /// <summary>Keep the caret line vertically centred in focus writing mode.</summary>
    public bool TypewriterScroll { get; set; } = true;

    /// <summary>Write the current file when the editor has been idle for a moment.</summary>
    public bool AutoSave { get; set; }

    public bool ReduceMotion { get; set; }

    public bool HighContrast { get; set; }

    public bool ShowReadingProgress { get; set; } = true;

    /// <summary>
    /// User-recorded key gestures keyed by shortcut action id. An empty value disables the
    /// shortcut; an absent key keeps the action's built-in default.
    /// </summary>
    public Dictionary<string, string> ShortcutOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Expanded sidebar directories (full paths), so the tree reopens as left.</summary>
    public List<string> ExpandedFolders { get; set; } = [];

    public string? LastFolder { get; set; }

    public string? LastFile { get; set; }

    public bool RestoreLastFile { get; set; } = true;

    /// <summary>
    /// Clean tabs remembered for the next launch. Only paths and lightweight position data are
    /// stored; unsaved text never goes here (drafts own that).
    /// </summary>
    public List<SessionTabState> SessionTabs { get; set; } = [];

    public string? ActiveSessionFile { get; set; }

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
        SidebarWidth = Math.Clamp(double.IsFinite(SidebarWidth) ? SidebarWidth : 236, 180, 360);
        EditorLineHeight = Math.Clamp(
            double.IsFinite(EditorLineHeight) ? EditorLineHeight : 1.55,
            1.2,
            2.0);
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

        var session = new List<SessionTabState>();
        var seenSessionPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var tab in SessionTabs ?? [])
        {
            if (tab is null || string.IsNullOrWhiteSpace(tab.Path))
            {
                continue;
            }

            var path = tab.Path.Trim();
            if (!seenSessionPaths.Add(path))
            {
                continue;
            }

            session.Add(new SessionTabState
            {
                Path = path,
                CaretOffset = Math.Max(0, tab.CaretOffset),
                ScrollOffset = Math.Max(0, tab.ScrollOffset)
            });
            if (session.Count == 20)
            {
                break;
            }
        }

        SessionTabs = session;
        ActiveSessionFile = string.IsNullOrWhiteSpace(ActiveSessionFile) ? null : ActiveSessionFile.Trim();

        var shortcuts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (ShortcutOverrides is not null)
        {
            foreach (var pair in ShortcutOverrides)
            {
                if (string.IsNullOrWhiteSpace(pair.Key) || shortcuts.Count >= 64)
                {
                    continue;
                }

                shortcuts[pair.Key.Trim()] = pair.Value?.Trim() ?? string.Empty;
            }
        }

        ShortcutOverrides = shortcuts;

        var expanded = new List<string>();
        var seenExpanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var path in ExpandedFolders ?? [])
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var trimmed = path.Trim();
            if (seenExpanded.Add(trimmed))
            {
                expanded.Add(trimmed);
                if (expanded.Count == 200)
                {
                    break;
                }
            }
        }

        ExpandedFolders = expanded;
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

/// <summary>One remembered tab: enough to reopen the file at the same place.</summary>
public sealed class SessionTabState
{
    public string Path { get; set; } = string.Empty;

    public int CaretOffset { get; set; }

    public double ScrollOffset { get; set; }
}
