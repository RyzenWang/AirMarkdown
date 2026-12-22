using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private CommandPaletteWindow? _commandPalette;

    private void OpenCommandPalette()
    {
        if (_commandPalette is not null)
        {
            _commandPalette.Activate();
            return;
        }

        var loc = _services.Localization;
        var items = new List<CommandPaletteItem>();
        var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (_folder is not null)
        {
            foreach (var path in FolderSearch.ListMarkdownFiles(_folder))
            {
                if (!seenFiles.Add(path))
                {
                    continue;
                }

                var relative = Path.GetRelativePath(_folder, path);
                var directory = Path.GetDirectoryName(relative);
                items.Add(new CommandPaletteItem(
                    Path.GetFileName(path),
                    string.IsNullOrEmpty(directory) ? loc.T("L.CommandFiles") : directory,
                    "IconDocument",
                    null,
                    () => _ = OpenPathWithPromptAsync(path)));
            }
        }

        foreach (var path in _services.Settings.RecentFiles.ToArray())
        {
            if (!File.Exists(path) || !seenFiles.Add(path))
            {
                continue;
            }

            items.Add(new CommandPaletteItem(
                Path.GetFileName(path),
                Path.GetDirectoryName(path) ?? loc.T("L.RecentFiles"),
                "IconHistory",
                null,
                () => _ = OpenPathWithPromptAsync(path)));
        }

        var command = loc.T("L.CommandCommands");
        string Hint(string id) => ShortcutCatalog.HintFor(_services.Settings, id);
        items.Add(new CommandPaletteItem(loc.T("L.OpenFile"), command, "IconFilePlus", Hint("openFile"),
            () => _ = PickAndOpenFileAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.OpenFolder"), command, "IconFolderOpen", Hint("openFolder"),
            () => _ = PickAndOpenFolderAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.OpenParentFolder"), command, "IconArrowUp", Hint("openParentFolder"),
            () => _ = OpenParentFolderAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.NewTabPlain"), command, "IconPlus", Hint("newTab"),
            () => _ = NewTabAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.NewFolder"), command, "IconFolderPlus", null,
            () => _ = NewFolderAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.Save"), command, "IconSave", Hint("save"),
            () => _ = SaveAsync(saveAs: false)));
        items.Add(new CommandPaletteItem(loc.T("L.SaveAs"), command, "IconSave", Hint("saveAs"),
            () => _ = SaveAsync(saveAs: true)));
        items.Add(new CommandPaletteItem(loc.T("L.ExportHtml"), command, "IconExport", null,
            () => _ = ExportHtmlAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.Print"), command, "IconPrint", Hint("print"),
            () => _ = PrintAsync()));
        items.Add(new CommandPaletteItem(loc.T("L.Find"), loc.T("L.Editor"), "IconSearch", Hint("find"),
            () => OpenFindBar(replace: false)));
        items.Add(new CommandPaletteItem(loc.T("L.Replace"), loc.T("L.Editor"), "IconSearch", Hint("replace"),
            () => OpenFindBar(replace: true)));
        items.Add(new CommandPaletteItem(loc.T("L.SearchTab"), loc.T("L.Files"), "IconSearch", Hint("folderSearch"),
            OpenFolderSearch));
        items.Add(new CommandPaletteItem(loc.T("L.Edit"), loc.T("L.View"), "IconEdit", null,
            () => SetViewMode(ViewEdit)));
        items.Add(new CommandPaletteItem(loc.T("L.Split"), loc.T("L.View"), "IconSplit", Hint("toggleView"),
            () => SetViewMode(ViewSplit)));
        items.Add(new CommandPaletteItem(loc.T("L.Preview"), loc.T("L.View"), "IconPreview", null,
            () => SetViewMode(ViewPreview)));
        items.Add(new CommandPaletteItem(loc.T("L.FocusModePlain"), loc.T("L.View"), "IconFocus", Hint("focusMode"),
            ToggleFocusMode));
        items.Add(new CommandPaletteItem(loc.T("L.ToggleSidebar"), loc.T("L.View"), "IconSidebar", Hint("toggleSidebar"),
            ToggleSidebar));
        items.Add(new CommandPaletteItem(loc.T("L.Theme"), loc.T("L.Appearance"), "IconMoon", Hint("toggleTheme"),
            ToggleTheme));
        items.Add(new CommandPaletteItem(loc.T("L.Language"), loc.T("L.Appearance"), "IconLanguage", Hint("toggleLanguage"),
            ToggleLanguage));
        items.Add(new CommandPaletteItem(loc.T("L.LocalHistory"), loc.T("L.Behavior"), "IconHistory", Hint("localHistory"),
            ShowLocalHistory));
        items.Add(new CommandPaletteItem(loc.T("L.Settings"), loc.T("L.CommandCommands"), "IconSettings", null,
            () => _ = SettingsWindow.ShowAsync(this, _services)));
        items.Add(new CommandPaletteItem(loc.T("L.Shortcuts"), loc.T("L.CommandCommands"), "IconInfo", Hint("toggleHelp"),
            () => _ = HelpWindow.ShowAsync(this, _services)));
        items.Add(new CommandPaletteItem(loc.T("L.About"), loc.T("L.CommandCommands"), "IconInfo", null,
            () => _ = AboutWindow.ShowAsync(this, _services)));

        var window = new CommandPaletteWindow(this, loc, items, _services.Settings.ReduceMotion);
        _commandPalette = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_commandPalette, window))
            {
                _commandPalette = null;
            }

            _paletteScrim.IsVisible = false;
            _paletteScrim.Opacity = 0;
        };
        window.Show(this);
        ShowPaletteScrim();
    }

    private void ShowPaletteScrim()
    {
        var reduceMotion = _services.Settings.ReduceMotion;
        _paletteScrim.Transitions = reduceMotion
            ? null
            : new Transitions
            {
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(160)
                }
            };
        _paletteScrim.IsVisible = true;
        if (reduceMotion)
        {
            _paletteScrim.Opacity = 1;
            return;
        }

        _paletteScrim.Opacity = 0;
        Dispatcher.UIThread.Post(
            () => _paletteScrim.Opacity = 1,
            DispatcherPriority.Background);
    }

    private void OpenFolderSearch()
    {
        SetSidebarMode(3);
        Dispatcher.UIThread.Post(() => _folderSearchBox?.Focus(), DispatcherPriority.Input);
    }
}
