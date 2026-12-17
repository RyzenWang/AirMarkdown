using System.Collections.ObjectModel;
using Avalonia.Controls;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    internal CommandPaletteWindow? CommandPaletteForTest => _commandPalette;

    internal void OpenCommandPaletteForTest() => OpenCommandPalette();

    internal void OpenFindBarForTest(bool replace) => OpenFindBar(replace);

    internal TextBox FindBoxForTest => _findBox;

    internal bool FindBarVisibleForTest => _findBar?.IsVisible == true;

    internal void FindNextForTest(bool backwards) => FindNextInEditor(backwards);

    internal void CloseFindBarForTest() => CloseFindBar();

    internal void SetSidebarModeForTest(int mode) => SetSidebarMode(mode);

    internal ObservableCollection<FolderSearchHit> SearchHitsForTest => _searchHits;

    internal TextBox FolderSearchBoxForTest => _folderSearchBox;

    internal Task RefreshFolderSearchForTestAsync() => RunFolderSearchAsync();

    internal Task<bool> RestoreSessionForTestAsync() => RestoreSessionAsync();

    internal void PersistSessionForTest() => PersistSession();

    internal bool SidebarVisibleForTest => _sidebar.IsVisible;

    internal void ToggleSidebarForTest() => ToggleSidebar();

    internal bool ContextBarVisibleForTest => _contextBar?.IsVisible == true;

    internal Border PaletteScrimForTest => _paletteScrim;

    internal void UpdateContextToolbarForTest() => UpdateContextToolbar();

    internal TextBlock ReadingProgressForTest => _readingProgressText;

    internal Button PreviewFocusForTest => _previewFocusButton;

    internal ListBox PreviewListForTest => _previewList;

    internal Task OpenFolderForTestAsync(string path) => OpenFolderAsync(path);

    internal Task RefreshFolderForTestAsync() => RefreshFolderAsync();

    internal System.Collections.ObjectModel.ObservableCollection<FolderEntry> VisibleFolderEntriesForTest =>
        _visibleFolderEntries;

    internal HashSet<string> ExpandedFoldersForTest => _expandedFolders;

}
