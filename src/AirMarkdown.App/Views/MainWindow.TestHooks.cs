using System.Collections.ObjectModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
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

    internal string CommandShortcutHintForTest => _commandShortcutText.Text ?? string.Empty;

    internal string StartShortcutHintForTest => _emptyShortcut.Text ?? string.Empty;

    internal void UpdateContextToolbarForTest() => UpdateContextToolbar();

    internal TextBlock ReadingProgressForTest => _readingProgressText;

    internal Button PreviewFocusForTest => _previewFocusButton;

    internal ListBox PreviewListForTest => _previewList;

    internal Button MoreButtonForTest => _moreButton;

    internal Popup? OpenMenuForTest => _openMenu;

    internal Task OpenFolderForTestAsync(string path) => OpenFolderAsync(path);

    internal Task OpenParentFolderForTestAsync() => OpenParentFolderAsync();

    internal string? CurrentFolderForTest => _folder;

    internal bool CanOpenParentFolderForTest => ParentFolder is not null;

    internal Task RefreshFolderForTestAsync() => RefreshFolderAsync();

    internal System.Collections.ObjectModel.ObservableCollection<FolderEntry> VisibleFolderEntriesForTest =>
        _visibleFolderEntries;

    internal HashSet<string> ExpandedFoldersForTest => _expandedFolders;

    internal async Task SetFileFilterForTestAsync(string text)
    {
        var before = _folderRefreshVersionForTest;
        _fileFilterBox.Text = text;
        var started = Environment.TickCount64;
        while (_folderRefreshVersionForTest == before &&
               Environment.TickCount64 - started < 3000)
        {
            await Task.Delay(25);
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        }

        if (_folderRefreshVersionForTest == before)
        {
            throw new TimeoutException("The file filter did not trigger a folder refresh.");
        }
    }

    internal void RestoreHistorySnapshotForTest(HistoryRecord record) => RestoreHistorySnapshot(record);

    internal void ForceCloseForTest()
    {
        _allowClose = true;
        Close();
    }

}
