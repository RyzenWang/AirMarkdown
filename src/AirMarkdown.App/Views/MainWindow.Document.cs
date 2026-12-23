using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using AirMarkdown.App.Preview;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Export;
using AirMarkdown.Core.Files;
using AvaloniaEdit.Document;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private int _folderRefreshVersionForTest;

    private readonly SemaphoreSlim _saveGate = new(1, 1);
    private DocumentStatistics _statistics;
    private bool _suppressOutlineSelection;
    private bool _pendingBenchmarkMark;
    private bool _isPickingFile;
    private bool _saving;

    private async Task PickAndOpenFileAsync()
    {
        if (_isPickingFile)
        {
            return;
        }

        _isPickingFile = true;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = _services.Localization.T("L.OpenFile"),
                AllowMultiple = false,
                FileTypeFilter =
                [
                    new FilePickerFileType("Markdown")
                    {
                        Patterns = ["*.md", "*.markdown", "*.mdown", "*.mkd"],
                        MimeTypes = ["text/markdown", "text/plain"]
                    }
                ]
            });

            if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
            {
                await OpenPathWithPromptAsync(path);
            }
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.OpenFailed", exception.Message);
        }
        finally
        {
            _isPickingFile = false;
        }
    }

    private async Task PickAndOpenFolderAsync()
    {
        if (_isPickingFile)
        {
            return;
        }

        _isPickingFile = true;
        try
        {
            var path = await PickFolderPathAsync();
            if (path is not null)
            {
                await OpenFolderAsync(path);
            }
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.FolderError", exception.Message);
        }
        finally
        {
            _isPickingFile = false;
        }
    }

    private async Task<string?> PickFolderPathAsync()
    {
        if (OperatingSystem.IsWindows())
        {
            var owner = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            return WindowsFolderPicker.Pick(owner, _services.Localization.T("L.OpenFolder"));
        }

        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = _services.Localization.T("L.OpenFolder"),
            AllowMultiple = false
        });

        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } path)
        {
            return path;
        }

        return null;
    }

    private async Task OpenPathWithPromptAsync(string path)
    {
        if (Directory.Exists(path))
        {
            await OpenFolderAsync(path);
            return;
        }

        if (!File.Exists(path))
        {
            await ShowMessageAsync("L.OpenFailed", _services.Localization.Format("L.FileMissing", path));
            return;
        }

        if (!FolderScanner.IsMarkdownFile(path))
        {
            await ShowMessageAsync("L.OpenFailed", _services.Localization.T("L.OpenFailed"), path);
            return;
        }

        if (!await ConfirmUnsavedAsync())
        {
            return;
        }

        await OpenFileAsync(path, checkUnsaved: false);
    }

    private async Task<bool> ConfirmUnsavedAsync()
    {
        if (!_dirty)
        {
            return true;
        }

        var choice = await UnsavedChangesDialog.ShowAsync(this, _services);
        return choice switch
        {
            UnsavedChoice.Save => await SaveAsync(saveAs: false),
            UnsavedChoice.Discard => true,
            _ => false
        };
    }

    internal Task OpenFileForTestAsync(string path) => OpenFileAsync(path, checkUnsaved: false);

    internal Task<bool> SaveForTestAsync() => SaveAsync(saveAs: false, skipExternalCheck: true);

    internal bool IsDirtyForTest => _dirty;

    internal bool HasExternalChangeForTest() => HasFileChangedOnDisk();

    internal Task SaveDraftForTestAsync() => SaveDraftAsync();

    internal AvaloniaEdit.TextEditor EditorForTest => _editor;

    private async Task OpenFileAsync(string path, bool checkUnsaved)
    {        if (checkUnsaved && !await ConfirmUnsavedAsync())
        {
            return;
        }

        var open = _tabs.FirstOrDefault(tab =>
            tab.Path is not null && string.Equals(tab.Path, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase));
        if (open is not null)
        {
            await ActivateTabAsync(open);
            return;
        }

        if (!ActiveTabCanBeReused)
        {
            CaptureActiveTab();
            AddTab();
        }

        _loadingDocument = true;
        try
        {
            var loaded = await DocumentFile.LoadAsync(path);
            Profile.Mark("file-loaded");
            _path = loaded.Path;
            if (_activeTab is not null)
            {
                _activeTab.Path = loaded.Path;
            }
            _encoding = loaded.Encoding;
            _newline = loaded.Newline;
            _lastWriteUtc = loaded.LastWriteTimeUtc;
            _fileLength = loaded.Length;
            _readOnly = loaded.IsReadOnly;
            _tooLarge = loaded.IsTooLarge;
            _ignoredExternalWrite = default;
            _ignoredExternalLength = -1;

            _suppressEditorEvents = true;
            InvalidateTextSnapshot();
            _editor.Document = new TextDocument(loaded.Text);
            if (_activeTab is not null)
            {
                _activeTab.Document = _editor.Document;
                _activeTab.LastSavedText = loaded.Text;
            }

            Profile.Mark("editor-doc-set");
            _editor.Encoding = loaded.Encoding.ToEncoding();
            _editor.IsModified = false;
            _editor.IsReadOnly = loaded.IsTooLarge;
            ApplyWordWrap();
            _suppressEditorEvents = false;
            _dirty = false;
            _lastDraft = null;

            var directory = Path.GetDirectoryName(loaded.Path);
            if (!string.IsNullOrEmpty(directory))
            {
                if (_folder is null || !IsInside(directory, _folder))
                {
                    await OpenFolderAsync(directory, preserveDocument: true);
                }
                else
                {
                    // Reveal a file opened from a nested directory (for example through the
                    // command palette) by expanding its ancestors, then sync the selected row.
                    ExpandAncestorsOfCurrentFile();
                    await RefreshFolderAsync();
                }
            }

            Profile.Mark("folder-done");
            _services.Settings.LastFile = loaded.Path;
            _services.Settings.RememberFile(loaded.Path);
            _services.SaveSettings();
            Profile.Mark("settings-saved");

            _editor.CaretOffset = 0;
            _editor.ScrollToHome();
            UpdateChrome();
            Profile.Mark("chrome-done");
            UpdateEditorVisibility();

            if (loaded.IsTooLarge)
            {
                await ShowMessageAsync("L.FileTooLarge", _services.Localization.T("L.FileTooLarge"));
            }
            else if (loaded.IsReadOnly)
            {
                SetStatusMessage(_services.Localization.T("L.FileReadOnly"), success: false);
            }
            else if (_services.Settings.WordWrap && !_editor.WordWrap)
            {
                SetStatusMessage(_services.Localization.T("L.WrapOffForLargeFile"), success: false);
            }

            await ParseAndRenderAsync(immediate: true, benchmark: true);
            WatchCurrentDocument();
            CaptureActiveTab();
        }
        catch (Exception exception)
        {
            _path = null;
            _dirty = false;
            WatchCurrentDocument();
            UpdateChrome();
            UpdateEditorVisibility();
            await ShowMessageAsync("L.OpenFailed", _services.Localization.T("L.OpenFailed"), exception.Message);
        }
        finally
        {
            _loadingDocument = false;
        }
    }

    private async Task OpenFolderAsync(string path, bool preserveDocument = true)
    {
        if (!Directory.Exists(path))
        {
            await ShowMessageAsync("L.FolderError", _services.Localization.T("L.FolderError"), path);
            return;
        }

        _folder = Path.GetFullPath(path);
        _services.Settings.RememberFolder(_folder);
        _services.SaveSettings();
        WatchCurrentFolder();
        Profile.Mark("folder-open-start");
        UpdateChrome();
        Profile.Mark("folder-open-chrome");
        await RefreshFolderAsync();
        Profile.Mark("folder-open-done");
    }

    private async Task RefreshFolderAsync()
    {
        if (_folder is null)
        {
            return;
        }

        _folderCancellation?.Cancel();
        _folderCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _folderCancellation = cancellation;

        try
        {
            ExpandAncestorsOfCurrentFile();
            var expanded = new HashSet<string>(_expandedFolders, StringComparer.OrdinalIgnoreCase);
            var filtering = !string.IsNullOrWhiteSpace(_fileFilterBox?.Text);
            var entries = filtering
                ? await FolderScanner.ScanAllAsync(_folder, cancellation.Token)
                : await FolderScanner.ScanVisibleAsync(_folder, expanded, cancellation.Token);
            Profile.Mark($"folder-scan-done entries={entries.Count}");
            if (cancellation.IsCancellationRequested)
            {
                return;
            }

            _suppressFileSelection = true;
            _folderEntries.Clear();
            foreach (var entry in entries)
            {
                _folderEntries.Add(entry);
            }

            UpdateVisibleFolderEntries();
            SelectFileInList();
            _suppressFileSelection = false;
            UpdateChrome();
            UpdateOutlineVisibility();
            _folderRefreshVersionForTest++;
        }
        catch (OperationCanceledException)
        {
            // A newer refresh won.
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.FolderError", _services.Localization.T("L.FolderError"), exception.Message);
        }
    }

    private void SelectFileInList()
    {
        if (_path is null)
        {
            _fileList.SelectedItem = null;
            return;
        }

        var match = _visibleFolderEntries.FirstOrDefault(entry =>
            !entry.IsDirectory && string.Equals(entry.FullPath, _path, StringComparison.OrdinalIgnoreCase));
        if (match is not null)
        {
            _fileList.SelectedItem = match;
        }
    }

    private static bool IsInside(string path, string folder)
    {
        var relative = Path.GetRelativePath(folder, path);
        return !relative.StartsWith("..", StringComparison.Ordinal) && !Path.IsPathRooted(relative);
    }

    private void OnFileSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressFileSelection ||
            _fileList.SelectedItems is { Count: > 1 } ||
            _fileList.SelectedItem is not FolderEntry entry)
        {
            return;
        }

        if (entry.IsDirectory)
        {
            _ = OpenFolderAsync(entry.FullPath);
        }
        else
        {
            _ = OpenPathWithPromptAsync(entry.FullPath);
        }
    }

    private void OnOutlineSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressOutlineSelection || _outlineList.SelectedItem is not OutlineItem item)
        {
            return;
        }

        var line = _editor.Document.GetLineByOffset(Math.Clamp(item.Start, 0, _editor.Document.TextLength));
        _editor.CaretOffset = line.Offset;
        _editor.ScrollToLine(line.LineNumber);
        ScrollPreviewToOffset(item.Start);
    }

    private Popup? _recentPopup;

    internal Popup? RecentPopupForTest => _recentPopup;

    private void ShowRecentFlyout()
    {
        _recentPopup?.Close();
        var items = new StackPanel { Spacing = 2, MinWidth = 250 };
        var added = 0;
        foreach (var path in _services.Settings.RecentFiles.ToArray())
        {
            if (!File.Exists(path))
            {
                _services.Settings.ForgetFile(path);
                continue;
            }

            var name = Path.GetFileName(path);
            var parent = Path.GetDirectoryName(path) ?? string.Empty;
            var text = new StackPanel { Spacing = 1 };
            text.Children.Add(new TextBlock
            {
                Text = name,
                FontSize = 12.5,
                MaxWidth = 220,
                Foreground = ThemeResources.Brush("Ink", Color.Parse("#1D232C")),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap
            });
            text.Children.Add(new TextBlock
            {
                Text = parent,
                FontSize = 10.5,
                MaxWidth = 220,
                Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
                TextTrimming = TextTrimming.CharacterEllipsis,
                TextWrapping = TextWrapping.NoWrap
            });

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            var icon = CreateIcon("IconDocument", 15);
            icon.Margin = new Thickness(0, 0, 9, 0);
            icon.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(icon);
            Grid.SetColumn(text, 1);
            row.Children.Add(text);

            var item = new Button
            {
                Content = row,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                MinHeight = 40,
                Padding = new Thickness(8, 6),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(7)
            };
            item.Click += (_, _) =>
            {
                _recentPopup?.Close();
                _ = OpenPathWithPromptAsync(path);
            };
            items.Children.Add(item);
            added++;
        }

        _services.SaveSettings();
        if (added == 0)
        {
            items.Children.Add(new TextBlock
            {
                Text = _services.Localization.T("L.NoRecent"),
                Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
                Margin = new Thickness(9, 8)
            });
        }

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(9, 5, 9, 7) };
        header.Children.Add(new TextBlock
        {
            Text = _services.Localization.T("L.RecentFiles"),
            FontSize = 10.5,
            FontWeight = FontWeight.SemiBold,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A"))
        });
        var count = new TextBlock
        {
            Text = added.ToString(),
            FontSize = 10.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetColumn(count, 1);
        header.Children.Add(count);

        var content = new StackPanel { Spacing = 2 };
        content.Children.Add(header);
        content.Children.Add(new ScrollViewer
        {
            Content = items,
            MaxHeight = 340,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        });

        var popup = new Popup
        {
            Child = new Border
            {
                Child = content,
                Width = 272,
                Background = ThemeResources.Brush("Surface", Color.Parse("#FBFAF7")),
                BorderBrush = ThemeResources.Brush("BorderStrong", Color.Parse("#C7BEB0")),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(11),
                Padding = new Thickness(6)
            },
            PlacementTarget = _recentButton,
            Placement = PlacementMode.Top,
            HorizontalOffset = 0,
            VerticalOffset = -8,
            IsLightDismissEnabled = true
        };
        if (_recentChevron is not null)
        {
            _recentChevron.RenderTransform = new RotateTransform(-90);
        }

        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_recentPopup, popup))
            {
                _recentPopup = null;
            }

            if (_recentChevron is not null)
            {
                _recentChevron.RenderTransform = null;
            }
        };
        _recentPopup = popup;
        popup.Open();
        PopupChrome.ApplyToNativePopup(popup);
    }

    private async Task<bool> SaveAsync(bool saveAs, bool skipExternalCheck = false)
    {
        if (_tooLarge)
        {
            await ShowMessageAsync("L.FileTooLarge", _services.Localization.T("L.FileTooLarge"));
            return false;
        }

        await _saveGate.WaitAsync();
        try
        {
            var target = _path;
            if (target is null || saveAs || _readOnly)
            {
                target = await PickSavePathAsync();
                if (target is null)
                {
                    return false;
                }

                saveAs = true;
            }
            else if (!skipExternalCheck && HasFileChangedOnDisk())
            {
                var choice = await ExternalChangeDialog.ShowAsync(this, _services);
                switch (choice)
                {
                    case ExternalChoice.Reload:
                        if (_dirty && !await ConfirmUnsavedAsync())
                        {
                            return false;
                        }

                        await OpenFileAsync(target, checkUnsaved: false);
                        return false;
                    case ExternalChoice.SaveAs:
                        target = await PickSavePathAsync();
                        if (target is null)
                        {
                            return false;
                        }

                        saveAs = true;
                        break;
                    case ExternalChoice.Overwrite:
                        try
                        {
                            var external = await DocumentFile.LoadAsync(target);
                            if (!external.IsTooLarge && external.Text.Length > 0)
                            {
                                await _services.History.RecordIfChangedAsync(
                                    target,
                                    external.Text,
                                    external.Encoding,
                                    external.Newline,
                                    "external-overwrite");
                            }
                        }
                        catch
                        {
                            // Preserving the on-disk version is best effort.
                        }

                        break;
                    default:
                        return false;
                }
            }

            var oldPath = _path;
            var savedText = GetEditorTextSnapshot();
            _saving = true;
            RefreshStatus();
            var result = await DocumentFile.SaveAsync(target, savedText, _encoding, _newline);
            _saving = false;
            if (!result.Success)
            {
                RefreshStatus();
                await ShowMessageAsync("L.SaveFailed", _services.Localization.T("L.SaveFailed"), result.Error);
                return false;
            }

            try
            {
                var baseline = _activeTab?.LastSavedText;
                if (oldPath is not null &&
                    baseline is not null &&
                    !string.Equals(baseline, savedText, StringComparison.Ordinal))
                {
                    await _services.History.RecordIfChangedAsync(
                        oldPath,
                        baseline,
                        _encoding,
                        _newline,
                        "before-save");
                }
            }
            catch
            {
                // A snapshot is a safety net; a failed write must not fail the save.
            }

            if (_activeTab is not null)
            {
                _activeTab.LastSavedText = savedText;
            }

            _path = Path.GetFullPath(target);
            _lastWriteUtc = result.LastWriteTimeUtc;
            _fileLength = result.BytesWritten;
            SilenceWatcherBriefly();
            _dirty = false;
            _editor.IsModified = false;
            _readOnly = false;
            _tooLarge = false;
            _editor.IsReadOnly = false;

            _services.Drafts.DeleteForPath(oldPath);
            _services.Drafts.DeleteForPath(_path);
            _lastDraft = null;

            _services.Settings.LastFile = _path;
            _services.Settings.RememberFile(_path);
            _services.Settings.LastFolder = Path.GetDirectoryName(_path);
            _services.SaveSettings();

            try
            {
                await _services.History.RecordIfChangedAsync(_path, savedText, _encoding, _newline, "save");
            }
            catch
            {
                // A snapshot is a safety net; a failed write must not fail the save.
            }

            if (oldPath is null || !string.Equals(Path.GetDirectoryName(oldPath), Path.GetDirectoryName(_path), StringComparison.OrdinalIgnoreCase))
            {
                await OpenFolderAsync(Path.GetDirectoryName(_path)!, preserveDocument: true);
            }
            else
            {
                await RefreshFolderAsync();
            }

            UpdateChrome();
            SetStatusMessage(_services.Localization.T("L.Saved"), success: true);
            WatchCurrentDocument();
            WatchCurrentFolder();
            CaptureActiveTab();
            return true;
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.SaveFailed", _services.Localization.T("L.SaveFailed"), exception.Message);
            return false;
        }
        finally
        {
            _saving = false;
            _saveGate.Release();
        }
    }

    private async Task<string?> PickSavePathAsync()
    {
        try
        {
            IStorageFolder? start = null;
            var directory = _path is not null ? Path.GetDirectoryName(_path) : _folder;
            if (!string.IsNullOrEmpty(directory))
            {
                start = await StorageProvider.TryGetFolderFromPathAsync(directory);
            }

            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = _services.Localization.T("L.Save"),
                SuggestedFileName = _path is not null ? Path.GetFileName(_path) : "untitled.md",
                DefaultExtension = "md",
                ShowOverwritePrompt = true,
                SuggestedStartLocation = start,
                FileTypeChoices =
                [
                    new FilePickerFileType("Markdown")
                    {
                        Patterns = ["*.md", "*.markdown", "*.mdown", "*.mkd"],
                        MimeTypes = ["text/markdown", "text/plain"]
                    }
                ]
            });

            return file?.TryGetLocalPath();
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.SaveFailed", _services.Localization.T("L.SaveFailed"), exception.Message);
            return null;
        }
    }

    private async Task SaveDraftAsync()
    {
        if (_draftSaving || _tabs.Count == 0)
        {
            return;
        }

        _draftSaving = true;
        try
        {
            // Background tabs keep their own dirty buffers; the active tab's mirror fields
            // are the authoritative values until the next CaptureActiveTab.
            foreach (var tab in _tabs.ToArray())
            {
                var active = ReferenceEquals(tab, _activeTab);
                if (active)
                {
                    if (!_dirty || _tooLarge)
                    {
                        continue;
                    }

                    await SaveDraftForTabAsync(tab, _path, GetEditorTextSnapshot(), _encoding, _newline);
                }
                else
                {
                    if (!tab.Dirty || tab.TooLarge)
                    {
                        continue;
                    }

                    await SaveDraftForTabAsync(tab, tab.Path, tab.Document.Text, tab.Encoding, tab.Newline);
                }
            }
        }
        catch
        {
            // Draft writing is best effort; the document in memory is still intact.
        }
        finally
        {
            _draftSaving = false;
        }
    }

    private async Task SaveDraftForTabAsync(
        DocumentTab tab,
        string? path,
        string text,
        TextEncodingKind encoding,
        string newline)
    {
        var existing = tab.Draft;
        if (existing is not null &&
            string.Equals(existing.Text, text, StringComparison.Ordinal) &&
            existing.Encoding == encoding &&
            existing.Newline == newline &&
            string.Equals(existing.OriginalPath, path, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var saved = await _services.Drafts.SaveAsync(path, text, encoding, newline);
        tab.Draft = saved;
        if (ReferenceEquals(tab, _activeTab))
        {
            _lastDraft = saved;
        }
    }

    private void DeleteCurrentDraft()
    {
        if (_lastDraft is not null)
        {
            _services.Drafts.Delete(_lastDraft);
            _lastDraft = null;
        }

        _services.Drafts.DeleteForPath(_path);
    }

    private async Task OfferDraftRecoveryAsync()
    {
        if (_services.Benchmark.Mode != BenchmarkMode.None)
        {
            return;
        }

        var drafts = _services.Drafts.List();
        if (drafts.Count == 0)
        {
            return;
        }

        var result = await DraftRecoveryDialog.ShowAsync(this, _services, drafts);
        if (result.DiscardAll)
        {
            foreach (var draft in drafts)
            {
                _services.Drafts.Delete(draft);
            }

            return;
        }

        if (result.Restore && result.Draft is { } restored)
        {
            await RestoreDraftAsync(restored);
        }
    }

    private async Task RestoreDraftAsync(DraftRecord draft)
    {
        _path = draft.OriginalPath;
        _encoding = draft.Encoding;
        _newline = draft.Newline;
        _lastDraft = draft;
        _readOnly = false;
        _tooLarge = false;
        _dirty = true;

        _suppressEditorEvents = true;
        InvalidateTextSnapshot();
        _editor.Document = new TextDocument(draft.Text);
        if (_activeTab is not null)
        {
            _activeTab.Document = _editor.Document;
        }

        _editor.Encoding = draft.Encoding.ToEncoding();
        _suppressEditorEvents = false;
        _editor.IsReadOnly = false;

        if (_path is not null)
        {
            var directory = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory) &&
                (_folder is null || !IsInside(directory, _folder)))
            {
                await OpenFolderAsync(directory, preserveDocument: true);
            }

            if (File.Exists(_path))
            {
                var info = new FileInfo(_path);
                _lastWriteUtc = info.LastWriteTimeUtc;
                _fileLength = info.Length;
            }
        }

        UpdateChrome();
        UpdateEditorVisibility();
        await ParseAndRenderAsync(immediate: true);
        SetStatusMessage(_services.Localization.T("L.RestoreDraft"), success: false);
    }

    private async Task HandleExternalChangeAsync()
    {
        if (_externalPromptOpen || _path is null)
        {
            return;
        }

        _externalPromptOpen = true;
        try
        {
            var choice = await ExternalChangeDialog.ShowAsync(this, _services);
            switch (choice)
            {
                case ExternalChoice.Reload:
                    await OpenFileAsync(_path, checkUnsaved: false);
                    break;
                case ExternalChoice.Overwrite:
                    await SaveAsync(saveAs: false, skipExternalCheck: true);
                    break;
                case ExternalChoice.SaveAs:
                    await SaveAsync(saveAs: true, skipExternalCheck: true);
                    break;
                default:
                    if (_path is not null)
                    {
                        try
                        {
                            var info = new FileInfo(_path);
                            _ignoredExternalWrite = info.LastWriteTimeUtc;
                            _ignoredExternalLength = info.Length;
                            _lastWriteUtc = info.LastWriteTimeUtc;
                            _fileLength = info.Length;
                        }
                        catch
                        {
                            _ignoredExternalLength = -1;
                        }
                    }

                    break;
            }
        }
        finally
        {
            _externalPromptOpen = false;
        }
    }

    /// <summary>
    /// Exports a temporary HTML copy and hands it to the default browser, whose print dialog
    /// can also save a PDF. This avoids bundling a PDF renderer in the AOT build.
    /// </summary>
    private async Task PrintAsync()
    {
        try
        {
            if (_document.Blocks.Count == 0)
            {
                return;
            }

            var documentDirectory = _path is not null ? Path.GetDirectoryName(_path) : _folder;
            var target = Path.Combine(Path.GetTempPath(), "AirMarkdown-print.html");
            var text = GetEditorTextSnapshot();
            var language = _services.Localization.Language;
            var fallback = _path is null ? "untitled" : Path.GetFileNameWithoutExtension(_path);
            var result = await Task.Run(() =>
            {
                var fresh = _parser.Parse(text);
                return HtmlExporter.Export(
                    fresh,
                    new HtmlExportOptions(
                        fallback,
                        language,
                        documentDirectory ?? Directory.GetCurrentDirectory(),
                        Path.GetDirectoryName(target)!,
                        long.MaxValue));
            });

            await File.WriteAllTextAsync(target, result.Html, new System.Text.UTF8Encoding(false));
            AppServices.OpenExternalPath(target);
            SetStatusMessage(_services.Localization.T("L.PrintOpened"), success: true);
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
        }
    }

    private async Task ExportHtmlAsync()
    {
        try
        {
            var fallback = _path is null ? "untitled" : Path.GetFileNameWithoutExtension(_path);
            var suggested = (_path is null ? "untitled" : Path.GetFileNameWithoutExtension(_path)) + ".html";
            IStorageFolder? start = null;
            var directory = _path is not null ? Path.GetDirectoryName(_path) : _folder;
            if (!string.IsNullOrEmpty(directory))
            {
                start = await StorageProvider.TryGetFolderFromPathAsync(directory);
            }

            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = _services.Localization.T("L.ExportTitle"),
                SuggestedFileName = suggested,
                DefaultExtension = "html",
                ShowOverwritePrompt = true,
                SuggestedStartLocation = start,
                FileTypeChoices =
                [
                    new FilePickerFileType("HTML")
                    {
                        Patterns = ["*.html", "*.htm"],
                        MimeTypes = ["text/html"]
                    }
                ]
            });

            if (file?.TryGetLocalPath() is not { } target)
            {
                return;
            }

            var text = GetEditorTextSnapshot();
            var documentDirectory = _path is not null ? Path.GetDirectoryName(_path) : _folder;
            var outputDirectory = Path.GetDirectoryName(target) ?? Directory.GetCurrentDirectory();
            var language = _services.Localization.Language;
            var result = await Task.Run(() =>
            {
                var fresh = _parser.Parse(text);
                return HtmlExporter.Export(
                    fresh,
                    new HtmlExportOptions(
                        fallback,
                        language,
                        documentDirectory ?? Directory.GetCurrentDirectory(),
                        outputDirectory,
                        _services.Settings.EmbedExportImages ? long.MaxValue : 5L * 1024 * 1024));
            });

            await File.WriteAllTextAsync(target, result.Html, new System.Text.UTF8Encoding(false));
            await ExportDoneDialog.ShowAsync(this, _services, target, result.ImagesFellBackToRelative, result.LinkedImageCount);
            SetStatusMessage(_services.Localization.Format("L.ExportDone", Path.GetFileName(target)), success: true);
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.ExportFailed", _services.Localization.T("L.ExportFailed"), exception.Message);
        }
    }

    private async Task ShowMessageAsync(string titleKey, string message, string? detail = null)
    {
        await MessageDialog.ShowAsync(this, _services, _services.Localization.T(titleKey), message, detail);
    }

    private void SetStatusMessage(string message, bool success)
    {
        _statusMessage = message;
        _statusMessageUntil = DateTime.UtcNow.AddSeconds(2.6);
        if (success)
        {
            _statusDot.Background = ThemeResources.Brush("Teal", Color.Parse("#2E6F63"));
        }
        else
        {
            _statusDot.Background = ThemeResources.Brush("Caution", Color.Parse("#B26B1F"));
        }

        _statusText.Text = message;
        _statusTimer.Stop();
        _statusTimer.Start();
    }

    private void UpdateStatusMessage()
    {
        if (string.IsNullOrEmpty(_statusMessage) || DateTime.UtcNow > _statusMessageUntil)
        {
            _statusMessage = string.Empty;
            RefreshStatus();
            return;
        }

        _statusText.Text = _statusMessage;
    }

    private void RefreshStatus()
    {
        if (_statusText is null)
        {
            return;
        }

        if (_saving)
        {
            _statusDot.Background = ThemeResources.Brush("Coral", Color.Parse("#3473F2"));
            _statusText.Text = _services.Localization.T("L.Saving");
        }
        else if (_dirty)
        {
            _statusDot.Background = ThemeResources.Brush("Caution", Color.Parse("#B26B1F"));
            _statusText.Text = _services.Localization.T("L.Unsaved");
        }
        else if (_path is null)
        {
            _statusDot.Background = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A"));
            _statusText.Text = _services.Localization.T("L.Ready");
        }
        else if (_readOnly)
        {
            _statusDot.Background = ThemeResources.Brush("Caution", Color.Parse("#B26B1F"));
            _statusText.Text = _services.Localization.T("L.ReadOnly");
        }
        else
        {
            _statusDot.Background = ThemeResources.Brush("Teal", Color.Parse("#0B8AA4"));
            _statusText.Text = _lastWriteUtc == default
                ? _services.Localization.T("L.Saved")
                : _services.Localization.Format(
                    "L.SavedAt",
                    _lastWriteUtc.ToLocalTime().ToString("HH:mm"));
        }

        _pathText.Text = _path ?? _folder ?? _services.Localization.T("L.NoDocument");
        _lineColText.Text = _services.Localization.Format("L.LineColumn", _lastCaretLine, _lastCaretColumn);
        _wordsText.Text = _services.Localization.Format("L.Words", _statistics.Words);
        _charsText.Text = _services.Localization.Format("L.Characters", _statistics.Characters);
        _encodingText.Text = _encoding.ToDisplayName();
        _newlineText.Text = _newline == NewlineText.CrLf ? "CRLF" : "LF";
        _viewText.Text = _viewMode switch
        {
            ViewEdit => _services.Localization.T("L.Edit"),
            ViewPreview => _services.Localization.T("L.Preview"),
            _ => _services.Localization.T("L.Split")
        };

        if (!string.IsNullOrEmpty(_statusMessage) && DateTime.UtcNow <= _statusMessageUntil)
        {
            _statusText.Text = _statusMessage;
        }
    }

    private void ApplyStatistics(DocumentStatistics statistics)
    {
        _statsGeneration++;
        _statistics = statistics;
        if (_wordsText is not null)
        {
            _wordsText.Text = _services.Localization.Format("L.Words", _statistics.Words);
            _charsText.Text = _services.Localization.Format("L.Characters", _statistics.Characters);
        }
    }

    private async Task RefreshStatisticsAsync()
    {
        var generation = ++_statsGeneration;
        var text = GetEditorTextSnapshot();
        DocumentStatistics statistics;
        try
        {
            statistics = await Task.Run(() => DocumentStatistics.Compute(text));
        }
        catch
        {
            return;
        }

        if (generation == _statsGeneration)
        {
            ApplyStatistics(statistics);
        }
    }

    /// <summary>Opens the key/value editor for a front matter block and writes it back.</summary>
    private async Task EditFrontMatterAsync(MarkdownBlock block)
    {
        if (_editor.IsReadOnly ||
            block.Start < 0 ||
            block.Length <= 0 ||
            block.Start + block.Length > _editor.Document.TextLength)
        {
            return;
        }

        var fields = ParseFrontMatterFields(block.Text);
        if (fields is null)
        {
            SetStatusMessage(_services.Localization.T("L.FrontMatterUnsupported"), success: false);
            return;
        }

        var result = await FrontMatterDialog.ShowAsync(this, _services, fields);
        if (result is null)
        {
            return;
        }

        _editor.Document.Replace(block.Start, block.Length, result);
        _editor.CaretOffset = block.Start;
        _editor.Focus();
    }

    private static List<(string Key, string Value)>? ParseFrontMatterFields(string text)
    {
        var fields = new List<(string Key, string Value)>();
        foreach (var rawLine in text.Split('\n'))
        {
            var line = rawLine.TrimEnd('\r');
            var trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#'))
            {
                continue;
            }

            if (line.Length > 0 && char.IsWhiteSpace(line[0]))
            {
                return null;
            }

            var colon = trimmed.IndexOf(':');
            if (colon <= 0)
            {
                return null;
            }

            var key = trimmed[..colon].Trim();
            var value = trimmed[(colon + 1)..].Trim();
            if (key.Length == 0)
            {
                return null;
            }

            fields.Add((key, value));
        }

        return fields;
    }

    private void OpenLinkFromPreview(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
            url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
        {
            AppServices.OpenExternalUrl(url);
            return;
        }

        if (url.StartsWith('#'))
        {
            ScrollToAnchor(url[1..]);
            return;
        }

        if (url.Contains("://", StringComparison.Ordinal))
        {
            return;
        }

        var baseDirectory = _path is not null ? Path.GetDirectoryName(_path) : _folder;
        if (baseDirectory is null)
        {
            return;
        }

        try
        {
            var decoded = Uri.UnescapeDataString(url.Split('#')[0].Replace('\\', '/'));
            var target = Path.GetFullPath(Path.Combine(baseDirectory, decoded));
            if (!File.Exists(target) && !Directory.Exists(target))
            {
                return;
            }

            if (File.Exists(target) && FolderScanner.IsMarkdownFile(target))
            {
                _ = OpenPathWithPromptAsync(target);
            }
            else
            {
                // PDFs, images and other documents go to the system's default application.
                AppServices.OpenExternalPath(target);
            }
        }
        catch
        {
            // A malformed relative link is ignored, not reported as a crash.
        }
    }

    /// <summary>
    /// Clicking a footnote marker or a table-of-contents entry scrolls both panes to the
    /// matching block. Headings use their slug; footnote definitions answer to "fn1", "fn2".
    /// </summary>
    private void ScrollToAnchor(string rawAnchor)
    {
        if (string.IsNullOrWhiteSpace(rawAnchor))
        {
            return;
        }

        string anchor;
        try
        {
            anchor = Uri.UnescapeDataString(rawAnchor);
        }
        catch
        {
            anchor = rawAnchor;
        }

        var referenceNumber = anchor.StartsWith("fnref", StringComparison.Ordinal) ? anchor[5..] : null;

        for (var i = 0; i < _blocks.Count; i++)
        {
            var candidate = _blocks[i];
            var matches = string.Equals(candidate.Anchor, anchor, StringComparison.Ordinal) ||
                          (candidate.Kind == BlockKind.FootnoteDefinition &&
                           string.Equals("fn" + candidate.FootnoteNumber, anchor, StringComparison.Ordinal)) ||
                          (referenceNumber is not null &&
                           candidate.Inlines.Any(run => run.Kind == InlineKind.FootnoteRef &&
                                                        string.Equals(run.Text, referenceNumber, StringComparison.Ordinal)));
            if (!matches)
            {
                continue;
            }

            _previewList.ScrollIntoView(i);
            if (candidate.Start >= 0 && candidate.Start <= _editor.Document.TextLength)
            {
                _editor.TextArea.Caret.Offset = candidate.Start;
                _editor.ScrollToLine(_editor.Document.GetLineByOffset(candidate.Start).LineNumber);
            }

            return;
        }
    }

    /// <summary>
    /// Flips "[ ]" and "[x]" inside the block the task list belongs to. The source text is the
    /// only state; the preview is rebuilt from it after the edit.
    /// </summary>
    private void ToggleTaskFromPreview(MarkdownBlock block)
    {
        if (_editor.IsReadOnly || block.Start < 0 || block.Length <= 0)
        {
            return;
        }

        var document = _editor.Document;
        if (block.Start + block.Length > document.TextLength)
        {
            return;
        }

        var text = document.GetText(block.Start, block.Length);
        var index = text.IndexOf("[ ]", StringComparison.Ordinal);
        var checkedIndex = text.IndexOf("[x]", StringComparison.OrdinalIgnoreCase);
        if (index < 0 || (checkedIndex >= 0 && checkedIndex < index))
        {
            index = checkedIndex;
        }

        if (index < 0)
        {
            return;
        }

        var replacement = text[index + 1] == ' ' ? "x" : " ";
        document.Replace(block.Start + index + 1, 1, replacement);
    }

    private async void CopyCodeToClipboard(string text)
    {
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            if (clipboard is not null)
            {
                await clipboard.SetTextAsync(text);
                SetStatusMessage(_services.Localization.T("L.Copied"), success: true);
            }
        }
        catch
        {
            // Clipboard access is best effort.
        }
    }

    private void DeleteDraftFor(string? path) => _services.Drafts.DeleteForPath(path);
}
