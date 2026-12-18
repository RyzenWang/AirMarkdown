using Avalonia.Input;
using AirMarkdown.Core.Files;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.App.Views;

public partial class MainWindow
{
    private readonly HashSet<string> _expandedFolders = new(StringComparer.OrdinalIgnoreCase);

    private FolderEntry? SelectedFileEntry => _fileList.SelectedItem as FolderEntry;

    private List<FolderEntry> SelectedFileEntries =>
        _fileList.SelectedItems?.OfType<FolderEntry>().ToList() ?? [];

    private void ExpandAncestorsOfCurrentFile()
    {
        if (_folder is null || _path is null || !IsInside(_path, _folder))
        {
            return;
        }

        var root = Path.GetFullPath(_folder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var directory = Path.GetDirectoryName(Path.GetFullPath(_path));
        while (!string.IsNullOrEmpty(directory) &&
               IsInside(directory, _folder) &&
               !string.Equals(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                   root,
                   StringComparison.OrdinalIgnoreCase))
        {
            _expandedFolders.Add(directory);
            directory = Path.GetDirectoryName(directory);
        }
    }

    private void ToggleFolderExpansion(string path)
    {
        if (!_expandedFolders.Add(path))
        {
            _expandedFolders.Remove(path);
        }

        PersistExpandedFolders();
        _services.SaveSettings();
        _ = RefreshFolderAsync();
    }

    private string? ParentFolder
    {
        get
        {
            if (string.IsNullOrEmpty(_folder))
            {
                return null;
            }

            try
            {
                return Directory.GetParent(_folder)?.FullName;
            }
            catch
            {
                return null;
            }
        }
    }

    private async Task OpenParentFolderAsync()
    {
        var parent = ParentFolder;
        if (parent is not null)
        {
            await OpenFolderAsync(parent);
        }
    }

    private void PersistExpandedFolders()
    {
        _services.Settings.ExpandedFolders = _expandedFolders.Take(200).ToList();
    }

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

    private async Task NewFolderAsync()
    {
        if (_folder is null)
        {
            await PickAndOpenFolderAsync();
            if (_folder is null)
            {
                return;
            }
        }

        var name = await TextInputDialog.ShowAsync(this, _services, "L.NewFolder", "new-folder");
        if (name is null)
        {
            return;
        }

        var trimmed = name.Trim();
        if (trimmed.Length == 0 ||
            trimmed is "." or ".." ||
            trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            trimmed.Contains('/') ||
            trimmed.Contains('\\'))
        {
            SetStatusMessage(_services.Localization.T("L.InvalidFileName"), success: false);
            return;
        }

        var parent = SelectedFileEntries is [FolderEntry { IsDirectory: true } selected] &&
                     IsInside(selected.FullPath, _folder)
            ? selected.FullPath
            : _folder;
        var target = Path.Combine(parent, trimmed);
        if (File.Exists(target) || Directory.Exists(target))
        {
            SetStatusMessage(_services.Localization.T("L.FileExists"), success: false);
            return;
        }

        try
        {
            Directory.CreateDirectory(target);
            _expandedFolders.Add(parent);
            PersistExpandedFolders();
            _services.SaveSettings();
            await RefreshFolderAsync();
            SetStatusMessage(_services.Localization.T("L.FolderCreated"), success: true);
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
    }

    private async Task RenameSelectedFileAsync()
    {
        var selected = SelectedFileEntries;
        if (_folder is null || selected.Count != 1)
        {
            return;
        }

        var entry = selected[0];

        var name = await TextInputDialog.ShowAsync(
            this,
            _services,
            entry.IsDirectory ? "L.RenameFolder" : "L.RenameFile",
            entry.Name);
        if (name is null || string.Equals(name, entry.Name, StringComparison.Ordinal))
        {
            return;
        }

        var target = entry.IsDirectory ? BuildFolderPath(name) : BuildFilePath(name);
        if (target is null)
        {
            return;
        }

        if (File.Exists(target) || Directory.Exists(target))
        {
            SetStatusMessage(_services.Localization.T("L.FileExists"), success: false);
            return;
        }

        try
        {
            if (entry.IsDirectory)
            {
                Directory.Move(entry.FullPath, target);
            }
            else
            {
                File.Move(entry.FullPath, target);
            }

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
        var selected = SelectedFileEntries;
        if (selected.Count == 0)
        {
            return;
        }

        if (selected.Any(entry => _tabs.Any(tab =>
                tab.Path is not null && IsSameOrInside(tab.Path, entry.FullPath))))
        {
            SetStatusMessage(_services.Localization.T("L.CloseFileFirst"), success: false);
            return;
        }

        var message = selected.Count == 1
            ? selected[0].IsDirectory
                ? _services.Localization.Format("L.DeleteFolderConfirm", selected[0].Name)
                : _services.Localization.Format("L.DeleteFileConfirm", selected[0].Name)
            : _services.Localization.Format("L.DeleteSelectedConfirm", selected.Count);
        if (!await ConfirmDialog.ShowAsync(
                this,
                _services,
                selected.Count == 1
                    ? selected[0].IsDirectory ? "L.DeleteFolder" : "L.DeleteFile"
                    : "L.DeleteFile",
                message))
        {
            return;
        }

        try
        {
            foreach (var entry in selected)
            {
                if (entry.IsDirectory)
                {
                    Directory.Delete(entry.FullPath, recursive: true);
                }
                else
                {
                    File.Delete(entry.FullPath);
                }
            }

            _services.Settings.RecentFiles.RemoveAll(path =>
                selected.Any(entry => IsSameOrInside(path, entry.FullPath)));
            foreach (var path in _expandedFolders
                         .Where(path => selected.Any(entry => IsSameOrInside(path, entry.FullPath)))
                         .ToArray())
            {
                _expandedFolders.Remove(path);
            }

            PersistExpandedFolders();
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

    private string? BuildFolderPath(string name)
    {
        var trimmed = name.Trim();
        if (trimmed.Length == 0 ||
            trimmed is "." or ".." ||
            trimmed.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            trimmed.Contains('/') ||
            trimmed.Contains('\\'))
        {
            SetStatusMessage(_services.Localization.T("L.InvalidFileName"), success: false);
            return null;
        }

        return Path.Combine(_folder!, trimmed);
    }

    private static bool IsSameOrInside(string candidate, string parent)
    {
        var fullCandidate = Path.GetFullPath(candidate);
        var fullParent = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (string.Equals(fullCandidate, fullParent, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return fullCandidate.StartsWith(
                   fullParent + Path.DirectorySeparatorChar,
                   StringComparison.OrdinalIgnoreCase) ||
               fullCandidate.StartsWith(
                   fullParent + Path.AltDirectorySeparatorChar,
                   StringComparison.OrdinalIgnoreCase);
    }

    private static string? ReplacePathPrefix(string candidate, string oldPrefix, string newPrefix)
    {
        if (!IsSameOrInside(candidate, oldPrefix))
        {
            return null;
        }

        var oldFull = Path.GetFullPath(oldPrefix).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var candidateFull = Path.GetFullPath(candidate);
        if (string.Equals(candidateFull, oldFull, StringComparison.OrdinalIgnoreCase))
        {
            return newPrefix;
        }

        return Path.Combine(newPrefix, candidateFull[(oldFull.Length + 1)..]);
    }

    private void UpdatePathsAfterRename(string oldPath, string newPath)
    {
        foreach (var tab in _tabs)
        {
            if (tab.Path is not null && ReplacePathPrefix(tab.Path, oldPath, newPath) is { } updated)
            {
                tab.Path = updated;
            }
        }

        if (_path is not null && ReplacePathPrefix(_path, oldPath, newPath) is { } newCurrent)
        {
            _path = newCurrent;
            _lastWriteUtc = File.GetLastWriteTimeUtc(newCurrent);
            _fileLength = new FileInfo(newCurrent).Length;
            WatchCurrentDocument();
            UpdateChrome();
            UpdateTabStrip();
        }

        foreach (var expanded in _expandedFolders.Where(path => IsSameOrInside(path, oldPath)).ToArray())
        {
            if (ReplacePathPrefix(expanded, oldPath, newPath) is { } updated)
            {
                _expandedFolders.Remove(expanded);
                _expandedFolders.Add(updated);
            }
        }

        PersistExpandedFolders();
        var recent = _services.Settings.RecentFiles;
        for (var i = 0; i < recent.Count; i++)
        {
            if (ReplacePathPrefix(recent[i], oldPath, newPath) is { } updated)
            {
                recent[i] = updated;
            }
        }

        _services.Settings.LastFile = _path;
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

    private async Task MoveFileAsync(FolderEntry source, FolderEntry targetFolder)
    {
        if (_folder is null ||
            source.IsDirectory ||
            !targetFolder.IsDirectory ||
            IsSameOrInside(source.FullPath, targetFolder.FullPath))
        {
            return;
        }

        var destination = Path.Combine(targetFolder.FullPath, source.Name);
        if (File.Exists(destination))
        {
            SetStatusMessage(_services.Localization.T("L.FileExists"), success: false);
            return;
        }

        try
        {
            File.Move(source.FullPath, destination);
            UpdatePathsAfterRename(source.FullPath, destination);
            await RefreshFolderAsync();
            SetStatusMessage(_services.Localization.Format("L.Renamed") + ": " + source.Name, success: true);
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
    }
}
