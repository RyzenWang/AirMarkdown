using Avalonia.Input;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    /// <summary>
    /// Runs user-recorded shortcuts before the built-in switch. When an action has a custom
    /// gesture (including an empty value that disables it), its old default values are
    /// swallowed so changing a shortcut cannot leave the previous one active.
    /// </summary>
    private bool TryHandleOverriddenShortcut(KeyEventArgs e)
    {
        var settings = _services.Settings;
        foreach (var action in ShortcutCatalog.Actions)
        {
            if (!ShortcutCatalog.IsOverridden(settings, action.Id))
            {
                continue;
            }

            if (ShortcutCatalog.Matches(ShortcutCatalog.EffectiveGesture(settings, action), e))
            {
                InvokeShortcutAction(action.Id);
                return true;
            }
        }

        foreach (var action in ShortcutCatalog.Actions)
        {
            if (!ShortcutCatalog.IsOverridden(settings, action.Id))
            {
                continue;
            }

            var effective = ShortcutCatalog.NormalizeGesture(
                ShortcutCatalog.EffectiveGesture(settings, action));
            foreach (var defaultGesture in action.DefaultGestures)
            {
                if (ShortcutCatalog.NormalizeGesture(defaultGesture) != effective &&
                    ShortcutCatalog.Matches(defaultGesture, e))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void InvokeShortcutAction(string actionId)
    {
        switch (actionId)
        {
            case "commandPalette":
                OpenCommandPalette();
                break;
            case "openFile":
                _ = PickAndOpenFileAsync();
                break;
            case "openFolder":
                _ = PickAndOpenFolderAsync();
                break;
            case "newTab":
                _ = NewTabAsync();
                break;
            case "save":
                _ = SaveAsync(saveAs: false);
                break;
            case "saveAs":
                _ = SaveAsync(saveAs: true);
                break;
            case "find":
                OpenSearch(replace: false);
                break;
            case "replace":
                OpenSearch(replace: true);
                break;
            case "folderSearch":
                OpenFolderSearch();
                break;
            case "closeTab":
                if (_activeTab is not null)
                {
                    _ = CloseTabAsync(_activeTab);
                }

                break;
            case "toggleView":
                SetViewMode((_viewMode + 1) % 3);
                break;
            case "print":
                _ = PrintAsync();
                break;
            case "toggleLanguage":
                ToggleLanguage();
                break;
            case "insertToc":
                InsertTableOfContents();
                break;
            case "copyAnchor":
                CopyHeadingAnchor();
                break;
            case "focusMode":
                ToggleFocusMode();
                break;
            case "toggleSidebar":
                ToggleSidebar();
                break;
            case "localHistory":
                ShowLocalHistory();
                break;
            case "toggleTheme":
                ToggleTheme();
                break;
            case "toggleHelp":
                _ = HelpWindow.ShowAsync(this, _services);
                break;
        }
    }
}
