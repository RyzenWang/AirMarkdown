using Avalonia.Input;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.App.Services;

/// <summary>One user-customizable command shortcut.</summary>
public sealed record ShortcutAction(string Id, string NameKey, params string[] DefaultGestures);

/// <summary>
/// The short, user-facing shortcut set. Formatting, table and navigation-edit keys stay
/// fixed and are listed in <see cref="ReservedGestures"/> so a recorded shortcut cannot
/// silently replace copy/paste or a formatting command.
/// </summary>
public static class ShortcutCatalog
{
    public static IReadOnlyList<ShortcutAction> Actions { get; } =
    [
        new("commandPalette", "L.CommandPalette", "Ctrl+Shift+P"),
        new("openFile", "L.OpenFile", "Ctrl+O"),
        new("openFolder", "L.OpenFolder", "Ctrl+Shift+O"),
        new("openParentFolder", "L.OpenParentFolder", "Alt+Up"),
        new("newTab", "L.NewTabPlain", "Ctrl+T", "Ctrl+N"),
        new("save", "L.Save", "Ctrl+S"),
        new("saveAs", "L.SaveAs", "Ctrl+Shift+S"),
        new("find", "L.Find", "Ctrl+F"),
        new("replace", "L.Replace", "Ctrl+H"),
        new("folderSearch", "L.ShortcutFolderSearch", "Ctrl+Shift+F"),
        new("closeTab", "L.CloseTab", "Ctrl+W"),
        new("toggleView", "L.ShortcutView", "Ctrl+E"),
        new("print", "L.Print", "Ctrl+P"),
        new("toggleLanguage", "L.Language", "Ctrl+Shift+L"),
        new("insertToc", "L.ShortcutToc", "Ctrl+Shift+T"),
        new("copyAnchor", "L.ShortcutAnchor", "Ctrl+Shift+A"),
        new("focusMode", "L.ShortcutFocus", "F11"),
        new("toggleSidebar", "L.ToggleSidebar"),
        new("localHistory", "L.LocalHistory"),
        new("toggleTheme", "L.Theme"),
        new("toggleHelp", "L.Shortcuts", "F1")
    ];

    /// <summary>Shortcuts owned by text editing, formatting, tables and view-local controls.</summary>
    public static IReadOnlyList<string> ReservedGestures { get; } =
    [
        "Ctrl+C", "Ctrl+V", "Ctrl+X", "Ctrl+Z", "Ctrl+Y", "Ctrl+Shift+Z", "Ctrl+A",
        "Ctrl+Home", "Ctrl+End", "Ctrl+Left", "Ctrl+Right", "Ctrl+Back", "Ctrl+Delete",
        "Ctrl+Tab", "Ctrl+Shift+Tab", "Ctrl+Shift+H", "Ctrl+Shift+Q", "Ctrl+Shift+X",
        "Ctrl+Shift+M", "Ctrl+Shift+D7", "Ctrl+Shift+D8", "Ctrl+Shift+C", "Ctrl+Shift+I",
        "Ctrl+B", "Ctrl+I", "Ctrl+K", "Ctrl+Shift+K",
        "Ctrl+D1", "Ctrl+D2", "Ctrl+D3", "Ctrl+D4", "Ctrl+D5", "Ctrl+D6",
        "Ctrl+OemPlus", "Ctrl+Add", "Ctrl+OemMinus", "Ctrl+Subtract", "Ctrl+D0", "Ctrl+NumPad0",
        "Alt+Return", "Alt+Back", "Alt+Right", "Alt+Left", "Alt+A",
        "F3", "Shift+F3", "F5", "Escape"
    ];

    public static bool IsOverridden(AppSettings settings, string actionId) =>
        settings.ShortcutOverrides.ContainsKey(actionId);

    public static string EffectiveGesture(AppSettings settings, ShortcutAction action)
    {
        return settings.ShortcutOverrides.TryGetValue(action.Id, out var custom)
            ? custom ?? string.Empty
            : action.DefaultGestures.FirstOrDefault() ?? string.Empty;
    }

    public static IReadOnlyList<string> EffectiveGestures(AppSettings settings, ShortcutAction action)
    {
        if (settings.ShortcutOverrides.TryGetValue(action.Id, out var custom))
        {
            return string.IsNullOrWhiteSpace(custom) ? [] : [custom!];
        }

        return action.DefaultGestures;
    }

    public static string DisplayGesture(AppSettings settings, ShortcutAction action, string emptyText)
    {
        var gestures = EffectiveGestures(settings, action);
        return gestures.Count == 0 ? emptyText : string.Join(" / ", gestures);
    }

    public static ShortcutAction? Find(string actionId) =>
        Actions.FirstOrDefault(action => action.Id == actionId);

    /// <summary>All current gestures for an action, e.g. "Ctrl+T / Ctrl+N"; empty when unbound.</summary>
    public static string HintFor(AppSettings settings, string actionId)
    {
        var action = Find(actionId);
        return action is null ? string.Empty : DisplayGesture(settings, action, string.Empty);
    }

    /// <summary>The first current gesture for an action; used in compact chrome hints.</summary>
    public static string PrimaryHintFor(AppSettings settings, string actionId)
    {
        var action = Find(actionId);
        return action is null ? string.Empty : EffectiveGestures(settings, action).FirstOrDefault() ?? string.Empty;
    }

    public static string NormalizeGesture(string? gesture)
    {
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return string.Empty;
        }

        var text = gesture.Trim();
        try
        {
            return KeyGesture.Parse(text).ToString();
        }
        catch
        {
            return text;
        }
    }

    public static bool TryParse(string? gesture, out KeyGesture? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(gesture))
        {
            return false;
        }

        try
        {
            parsed = KeyGesture.Parse(gesture.Trim());
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool Matches(string? gesture, KeyEventArgs e)
    {
        return TryParse(gesture, out var parsed) && parsed is not null && parsed.Matches(e);
    }

    /// <summary>Finds another customizable command already using the same gesture.</summary>
    public static ShortcutAction? FindConflict(AppSettings settings, ShortcutAction current, string gesture)
    {
        var normalized = NormalizeGesture(gesture);
        foreach (var action in Actions)
        {
            if (ReferenceEquals(action, current))
            {
                continue;
            }

            foreach (var candidate in EffectiveGestures(settings, action))
            {
                if (NormalizeGesture(candidate) == normalized)
                {
                    return action;
                }
            }
        }

        return null;
    }

    public static bool IsReserved(string gesture)
    {
        var normalized = NormalizeGesture(gesture);
        return ReservedGestures.Any(candidate => NormalizeGesture(candidate) == normalized);
    }

    /// <summary>Allows function keys and gestures with a real modifier; rejects plain typing keys.</summary>
    public static bool IsRecordableGesture(KeyGesture gesture)
    {
        if (gesture.KeyModifiers == KeyModifiers.None)
        {
            var name = gesture.Key.ToString();
            return name.Length >= 2 && name[0] == 'F' &&
                   int.TryParse(name.AsSpan(1), out var number) && number is >= 1 and <= 24;
        }

        return true;
    }
}
