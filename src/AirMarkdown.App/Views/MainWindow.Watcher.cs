using Avalonia.Threading;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private readonly FileChangeWatcher _fileWatcher = new();

    /// <summary>
    /// Watcher notifications caused by our own save are ignored until this moment: an atomic
    /// save replaces the file, so the watcher fires immediately after the writer finished.
    /// </summary>
    private DateTime _watcherQuietUntil = DateTime.MinValue;

    private void StartWatching()
    {
        _fileWatcher.FileChanged += OnWatchedFileChanged;
        _fileWatcher.FolderChanged += OnWatchedFolderChanged;
    }

    /// <summary>Points the watcher at the current document, or stops it for an untitled buffer.</summary>
    private void WatchCurrentDocument()
    {
        _fileWatcher.WatchFile(_path);
    }

    private void WatchCurrentFolder()
    {
        _fileWatcher.WatchFolder(_folder);
    }

    private void SilenceWatcherBriefly()
    {
        _watcherQuietUntil = DateTime.UtcNow.AddSeconds(1.5);
    }

    private bool WatcherIsQuiet => DateTime.UtcNow < _watcherQuietUntil;

    private void OnWatchedFileChanged(string path)
    {
        Dispatcher.UIThread.Post(() => _ = HandleWatchedFileChangeAsync(path), DispatcherPriority.Background);
    }

    private void OnWatchedFolderChanged(string folder)
    {
        Dispatcher.UIThread.Post(() => _ = HandleWatchedFolderChangeAsync(folder), DispatcherPriority.Background);
    }

    private async Task HandleWatchedFileChangeAsync(string path)
    {
        if (WatcherIsQuiet || _isClosing || _loadingDocument || _externalPromptOpen || _path is null)
        {
            return;
        }

        if (!string.Equals(path, _path, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        // Unsaved edits win: reloading would throw them away. The state bar keeps showing the
        // dirty mark, and the next save asks what to do about the changed file.
        if (_dirty || !HasFileChangedOnDisk())
        {
            return;
        }

        if (_lastWriteUtc == _ignoredExternalWrite && _fileLength == _ignoredExternalLength)
        {
            return;
        }

        await HandleExternalChangeAsync();
    }

    private async Task HandleWatchedFolderChangeAsync(string folder)
    {
        if (WatcherIsQuiet || _isClosing || _loadingDocument || _folder is null)
        {
            return;
        }

        if (!string.Equals(folder, _folder, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        await RefreshFolderAsync();
    }

    protected override void OnClosed(EventArgs e)
    {
        _fileWatcher.Dispose();
        base.OnClosed(e);
    }
}
