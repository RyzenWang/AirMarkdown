using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private readonly ObservableCollection<FolderEntry> _visibleFolderEntries = [];
    private readonly ObservableCollection<FolderSearchHit> _searchHits = [];
    private readonly DispatcherTimer _folderSearchDebounce = new() { Interval = TimeSpan.FromMilliseconds(260) };
    private CancellationTokenSource? _searchCancellation;
    private int _searchGeneration;
    private bool _suppressSearchSelection;
    private bool _sidebarDragging;
    private double _sidebarDragStartWidth;

    private void ToggleSidebar()
    {
        _services.Settings.SidebarCollapsed = !_services.Settings.SidebarCollapsed;
        _services.SaveSettings();
        ApplySidebarLayout();
    }

    private void ApplySidebarLayout()
    {
        if (_bodyGrid is null || _sidebar is null)
        {
            return;
        }

        var hidden = _services.Settings.SidebarCollapsed || _focusMode;
        var width = Math.Clamp(_services.Settings.SidebarWidth, 180, 360);
        _sidebar.IsVisible = !hidden;
        if (_sidebarResizeHandle is not null)
        {
            _sidebarResizeHandle.IsVisible = !hidden;
        }

        _bodyGrid.ColumnDefinitions[0].Width = new GridLength(hidden ? 0 : width);
        _bodyGrid.ColumnDefinitions[1].Width = new GridLength(hidden ? 0 : 10);
    }

    private void OnSidebarResizePressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(_sidebarResizeHandle).Properties.IsLeftButtonPressed)
        {
            return;
        }

        _sidebarDragging = true;
        _sidebarDragStartWidth = _services.Settings.SidebarWidth;
        e.Pointer.Capture(_sidebarResizeHandle);
        e.Handled = true;
    }

    private void OnSidebarResizeMoved(object? sender, PointerEventArgs e)
    {
        if (!_sidebarDragging || _bodyGrid is null)
        {
            return;
        }

        var x = e.GetPosition(_bodyGrid).X;
        var max = Math.Min(360, Math.Max(180, _bodyGrid.Bounds.Width - 500));
        _services.Settings.SidebarWidth = Math.Clamp(x, 180, Math.Max(180, max));
        ApplySidebarLayout();
    }

    private void OnSidebarResizeReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_sidebarDragging)
        {
            return;
        }

        _sidebarDragging = false;
        e.Pointer.Capture(null);
        _services.Settings.SidebarWidth = Math.Clamp(_services.Settings.SidebarWidth, 180, 360);
        ApplySidebarLayout();
        _services.SaveSettings();
    }

    private void SetSidebarMode(int mode)
    {
        _sidebarMode = Math.Clamp(mode, 0, 3);
        if (_fileListHost is not null)
        {
            _fileListHost.IsVisible = _sidebarMode == 0;
            _outlineHost.IsVisible = _sidebarMode == 1;
            _recentHost.IsVisible = _sidebarMode == 2;
            _searchHost.IsVisible = _sidebarMode == 3;
            _recentButton.IsVisible = _sidebarMode == 0;
        }

        UpdateSegmentStates();
        UpdateOutlineVisibility();
        if (_sidebarMode == 2)
        {
            RefreshRecentPanel();
        }
        else if (_sidebarMode == 3 && _folderSearchBox is not null)
        {
            Dispatcher.UIThread.Post(() => _folderSearchBox.Focus(), DispatcherPriority.Input);
        }
    }

    private void UpdateSegmentStates()
    {
        if (_editToggle is null)
        {
            return;
        }

        ApplyViewSegment(_editToggle, _viewMode == ViewEdit);
        ApplyViewSegment(_splitToggle, _viewMode == ViewSplit);
        ApplyViewSegment(_previewToggle, _viewMode == ViewPreview);
        ApplySegment(_filesTab, _sidebarMode == 0);
        ApplySegment(_outlineTab, _sidebarMode == 1);
        if (_recentTab is not null)
        {
            ApplySegment(_recentTab, _sidebarMode == 2);
        }
        if (_searchTab is not null)
        {
            ApplySegment(_searchTab, _sidebarMode == 3);
        }
    }

    private void UpdateSidebarTabSelection()
    {
        if (_filesTab is null)
        {
            return;
        }

        ApplySegment(_filesTab, _sidebarMode == 0);
        ApplySegment(_outlineTab, _sidebarMode == 1);
        ApplySegment(_recentTab, _sidebarMode == 2);
        ApplySegment(_searchTab, _sidebarMode == 3);
    }

    private static void ApplyViewSegment(Button button, bool active)
    {
        if (active)
        {
            if (!button.Classes.Contains("active"))
            {
                button.Classes.Add("active");
            }
        }
        else
        {
            button.Classes.Remove("active");
        }

        var onCoral = ThemeResources.Brush("OnCoral", Colors.White);
        var secondary = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"));
        button.Foreground = active ? onCoral : secondary;
        if (button.Content is Avalonia.Controls.Shapes.Path path)
        {
            path.Stroke = active ? onCoral : secondary;
        }
        else if (button.Content is IconVisual icon)
        {
            icon.Path.Stroke = active ? onCoral : secondary;
        }
    }

    private static void ApplySegment(Button button, bool active)
    {
        if (button is null)
        {
            return;
        }

        var ink = ThemeResources.Brush("Ink", Color.Parse("#17263B"));
        var secondary = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"));
        button.Background = active
            ? ThemeResources.Brush("Surface", Color.Parse("#FFFFFF"))
            : Brushes.Transparent;
        button.Foreground = active ? ink : secondary;

        switch (button.Content)
        {
            case Avalonia.Controls.Shapes.Path path:
                path.Stroke = active ? ink : secondary;
                break;
            case IconVisual icon:
                icon.Path.Stroke = active ? ink : secondary;
                break;
            case TextBlock text:
                text.Foreground = active ? ink : secondary;
                break;
        }
    }

    private void UpdateOutlineVisibility()
    {
        UpdateFolderChrome();

        if (_outlineHost?.Tag is TextBlock outlineEmpty)
        {
            outlineEmpty.IsVisible = _outlineHost.IsVisible && _outline.Count == 0;
        }
    }

    private void UpdateFolderChrome()
    {
        var hasParent = ParentFolder is not null;
        if (_folderUpButton is not null)
        {
            _folderUpButton.IsVisible = _folder is not null;
            _folderUpButton.IsEnabled = hasParent;
            _folderUpButton.Opacity = hasParent ? 1.0 : 0.35;
        }

        if (_folderEmptyPanel is null)
        {
            return;
        }

        var filtering = !string.IsNullOrWhiteSpace(_fileFilterBox?.Text);
        _folderEmptyText.Text = filtering
            ? _services.Localization.T("L.FilterNoMatches")
            : _services.Localization.T("L.FolderEmpty");
        _folderEmptyPanel.IsVisible =
            _fileListHost is { IsVisible: true } &&
            _folder is not null &&
            _visibleFolderEntries.Count == 0;
        _folderEmptyParentButton.IsVisible = hasParent;
    }

    private void UpdateVisibleFolderEntries()
    {
        var query = _fileFilterBox?.Text?.Trim() ?? string.Empty;
        _visibleFolderEntries.Clear();
        if (query.Length == 0)
        {
            foreach (var entry in _folderEntries)
            {
                _visibleFolderEntries.Add(entry);
            }
        }
        else
        {
            // While filtering, include every matching descendant and all of its ancestor
            // directories, even if those folders were collapsed in the normal tree.
            var include = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in _folderEntries)
            {
                if (entry.IsDirectory)
                {
                    continue;
                }

                var relative = _folder is null ? entry.Name : Path.GetRelativePath(_folder, entry.FullPath);
                if (!entry.Name.Contains(query, StringComparison.OrdinalIgnoreCase) &&
                    !relative.Contains(query, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                include.Add(Path.GetFullPath(entry.FullPath));
                var directory = Path.GetDirectoryName(entry.FullPath);
                while (!string.IsNullOrEmpty(directory) &&
                       _folder is not null &&
                       IsInside(directory, _folder))
                {
                    include.Add(Path.GetFullPath(directory));
                    var parent = Path.GetDirectoryName(directory);
                    if (string.IsNullOrEmpty(parent) ||
                        string.Equals(parent, directory, StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    directory = parent;
                }
            }

            foreach (var entry in _folderEntries)
            {
                if (include.Contains(Path.GetFullPath(entry.FullPath)))
                {
                    _visibleFolderEntries.Add(entry.IsDirectory ? entry with { IsExpanded = true } : entry);
                }
            }
        }

        UpdateOutlineVisibility();
    }

    private void OnFileFilterChanged(object? sender, TextChangedEventArgs e)
    {
        if (_fileList is null)
        {
            return;
        }

        UpdateVisibleFolderEntries();
        _suppressFileSelection = true;
        _fileList.ItemsSource = _visibleFolderEntries;
        SelectFileInList();
        _suppressFileSelection = false;
        UpdateOutlineVisibility();
        _ = RefreshFolderAsync();
    }

    private void RefreshRecentPanel()
    {
        if (_recentPanel is null)
        {
            return;
        }

        _recentPanel.Children.Clear();
        var added = 0;
        foreach (var path in _services.Settings.RecentFiles.ToArray())
        {
            if (!File.Exists(path))
            {
                _services.Settings.ForgetFile(path);
                continue;
            }

            var item = BuildRecentPanelItem(path);
            _recentPanel.Children.Add(item);
            added++;
        }

        _services.SaveSettings();
        if (_recentEmptyText is not null)
        {
            _recentEmptyText.IsVisible = added == 0;
        }
    }

    private Button BuildRecentPanelItem(string path)
    {
        var name = Path.GetFileName(path);
        var parent = Path.GetDirectoryName(path) ?? string.Empty;
        var text = new StackPanel { Spacing = 1 };
        text.Children.Add(new TextBlock
        {
            Text = name,
            FontSize = 12,
            Foreground = ThemeResources.Brush("Ink", Color.Parse("#17263B")),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap
        });
        text.Children.Add(new TextBlock
        {
            Text = parent,
            FontSize = 10,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextWrapping = TextWrapping.NoWrap
        });

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var icon = CreateIcon("IconDocument", 14, "InkSecondary");
        icon.Margin = new Thickness(0, 0, 8, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(icon);
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        var button = new Button
        {
            Content = row,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Height = 44,
            Padding = new Thickness(7, 5),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8)
        };
        HoverTip.Attach(button, path);
        button.Click += (_, _) => _ = OpenPathWithPromptAsync(path);
        return button;
    }

    private void OnFolderSearchChanged(object? sender, TextChangedEventArgs e)
    {
        _folderSearchDebounce.Stop();
        _folderSearchDebounce.Start();
    }

    private async void OnFolderSearchDebounceTick(object? sender, EventArgs e)
    {
        _folderSearchDebounce.Stop();
        await RunFolderSearchAsync();
    }

    private async Task RunFolderSearchAsync()
    {
        if (_folder is null || _folderSearchBox is null)
        {
            _searchHits.Clear();
            if (_searchCountText is not null)
            {
                _searchCountText.Text = string.Empty;
            }

            return;
        }

        var query = _folderSearchBox.Text?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            _searchHits.Clear();
            if (_searchCountText is not null)
            {
                _searchCountText.Text = string.Empty;
            }

            return;
        }

        _searchCancellation?.Cancel();
        _searchCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _searchCancellation = cancellation;
        var generation = ++_searchGeneration;
        var options = new TextSearchOptions(
            MatchCase: _searchCaseToggle?.IsChecked == true,
            WholeWord: _searchWholeWordToggle?.IsChecked == true,
            Regex: _searchRegexToggle?.IsChecked == true);
        if (_searchCountText is not null)
        {
            _searchCountText.Text = _services.Localization.T("L.Searching");
        }

        try
        {
            var hits = await FolderSearch.SearchAsync(
                _folder, query, options, FolderSearch.MaxResults, cancellation.Token);
            if (cancellation.IsCancellationRequested || generation != _searchGeneration)
            {
                return;
            }

            _suppressSearchSelection = true;
            _searchHits.Clear();
            foreach (var hit in hits)
            {
                _searchHits.Add(hit);
            }

            _searchResultsList.ItemsSource = _searchHits;
            _suppressSearchSelection = false;
            if (_searchCountText is not null)
            {
                _searchCountText.Text = hits.Count == 0
                    ? _services.Localization.T("L.SearchNoResults")
                    : _services.Localization.Format("L.SearchResults", hits.Count);
            }
        }
        catch (OperationCanceledException)
        {
            // A newer query won.
        }
        catch
        {
            if (_searchCountText is not null)
            {
                _searchCountText.Text = _services.Localization.T("L.SearchNoResults");
            }
        }
    }

    private async void OnSearchResultSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (_suppressSearchSelection || _searchResultsList.SelectedItem is not FolderSearchHit hit)
        {
            return;
        }

        _searchResultsList.SelectedItem = null;
        await OpenSearchHitAsync(hit);
    }

    private async Task OpenSearchHitAsync(FolderSearchHit hit)
    {
        await OpenFileAsync(hit.Path, checkUnsaved: false);
        if (_path is null ||
            !string.Equals(Path.GetFullPath(_path), Path.GetFullPath(hit.Path), StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (_editor.Document.LineCount > 0)
        {
            var line = _editor.Document.GetLineByNumber(Math.Clamp(hit.LineNumber, 1, _editor.Document.LineCount));
            _editor.CaretOffset = Math.Min(line.EndOffset, line.Offset + Math.Max(0, hit.Column - 1));
            _editor.ScrollToLine(line.LineNumber);
            _editor.Focus();
        }
    }
}
