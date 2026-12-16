using Avalonia.Input;
using AirMarkdown.Core.Files;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.App.Views;

public partial class MainWindow
{
    private FolderEntry? SelectedFileEntry => _fileList.SelectedItem as FolderEntry;

    private async Task NewFileAsync()
    {
        if (_folder is null)
        {
            await PickAndOpenFolderAsync();
            if (_folder is null)
            {
                return;
            }
        }

        var name = await TextInputDialog.ShowAsync(this, _services, "L.NewFile", "untitled.md");
        if (name is null)
        {
            return;
        }

        var path = BuildFilePath(name);
        if (path is null)
        {
            return;
        }

        if (File.Exists(path))
        {
            SetStatusMessage(_services.Localization.T("L.FileExists"), success: false);
            return;
        }

        try
        {
            await AtomicFileWriter.WriteAllBytesAsync(path, ReadOnlyMemory<byte>.Empty, flushToDisk: false);
            await RefreshFolderAsync();
            await OpenPathWithPromptAsync(path);
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
    }

    private async Task RenameSelectedFileAsync()
    {
        if (_folder is null || SelectedFileEntry is not { IsDirectory: false } entry)
        {
            return;
        }

        var name = await TextInputDialog.ShowAsync(this, _services, "L.RenameFile", entry.Name);
        if (name is null || string.Equals(name, entry.Name, StringComparison.Ordinal))
        {
            return;
        }

        var target = BuildFilePath(name);
        if (target is null)
        {
            return;
        }

        if (File.Exists(target))
        {
            SetStatusMessage(_services.Localization.T("L.FileExists"), success: false);
            return;
        }

        try
        {
            File.Move(entry.FullPath, target);
            UpdatePathsAfterRename(entry.FullPath, target);
            await RefreshFolderAsync();
            SetStatusMessage(_services.Localization.T("L.Renamed"), success: true);
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
    }

    private async Task DeleteSelectedFileAsync()
    {
        if (SelectedFileEntry is not { IsDirectory: false } entry)
        {
            return;
        }

        var fullPath = Path.GetFullPath(entry.FullPath);
        if (_tabs.Any(tab => tab.Path is not null &&
                             string.Equals(Path.GetFullPath(tab.Path), fullPath, StringComparison.OrdinalIgnoreCase)))
        {
            SetStatusMessage(_services.Localization.T("L.CloseFileFirst"), success: false);
            return;
        }

        var message = _services.Localization.Format("L.DeleteFileConfirm", entry.Name);
        if (!await ConfirmDialog.ShowAsync(this, _services, "L.DeleteFile", message))
        {
            return;
        }

        try
        {
            File.Delete(entry.FullPath);
            _services.Settings.RecentFiles.RemoveAll(path =>
                string.Equals(Path.GetFullPath(path), fullPath, StringComparison.OrdinalIgnoreCase));
            _services.SaveSettings();
            await RefreshFolderAsync();
            SetStatusMessage(_services.Localization.T("L.Deleted"), success: true);
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
    }

    private string? BuildFilePath(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0 ||
            trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            trimmed.Contains('/') ||
            trimmed.Contains('\\'))
        {
            SetStatusMessage(_services.Localization.T("L.InvalidFileName"), success: false);
            return null;
        }

        if (!trimmed.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            trimmed += ".md";
        }

        return Path.Combine(_folder!, trimmed);
    }

    private void UpdatePathsAfterRename(string oldPath, string newPath)
    {
        var oldFull = Path.GetFullPath(oldPath);
        foreach (var tab in _tabs)
        {
            if (tab.Path is not null &&
                string.Equals(Path.GetFullPath(tab.Path), oldFull, StringComparison.OrdinalIgnoreCase))
            {
                tab.Path = newPath;
            }
        }

        if (_path is not null && string.Equals(Path.GetFullPath(_path), oldFull, StringComparison.OrdinalIgnoreCase))
        {
            _path = newPath;
            _lastWriteUtc = File.GetLastWriteTimeUtc(newPath);
            _fileLength = new FileInfo(newPath).Length;
            WatchCurrentDocument();
            UpdateChrome();
            UpdateTabStrip();
        }

        var recent = _services.Settings.RecentFiles;
        for (var i = 0; i < recent.Count; i++)
        {
            if (string.Equals(Path.GetFullPath(recent[i]), oldFull, StringComparison.OrdinalIgnoreCase))
            {
                recent[i] = newPath;
            }
        }

        _services.SaveSettings();
    }

    private void OnFileListKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.F2)
        {
            e.Handled = true;
            _ = RenameSelectedFileAsync();
        }
        else if (e.Key == Key.Delete)
        {
            e.Handled = true;
            _ = DeleteSelectedFileAsync();
        }
    }
}
