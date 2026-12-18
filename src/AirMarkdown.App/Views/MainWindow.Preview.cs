using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AirMarkdown.App.Preview;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.App.Editing;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private readonly DispatcherTimer _scrollSyncTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private ScrollViewer? _editorScrollViewer;
    private ScrollViewer? _previewScrollViewer;
    private DateTime _previewProgrammaticScrollUntil;
    private bool _previewPointerDown;
    private CurrentParagraphRenderer? _paragraphRenderer;

    /// <summary>Set when the text changed, cleared once the preview reflects it.</summary>
    private bool _previewDirty = true;
    private bool _renderedWrapCodeBlocks;
    private string _snapshotText = string.Empty;
    private bool _snapshotValid;
    private int _statsGeneration;

    internal Func<string, CancellationToken, BlockDocument>? ParseHookForTest { get; set; }

    internal Task ParseAndRenderForTestAsync() => ParseAndRenderAsync(immediate: true);

    internal BlockDocument ParsedDocumentForTest => _document;

    internal bool PreviewDirtyForTest => _previewDirty;

    /// <summary>
    /// Returns one cached full-text copy per edit generation. Parsing, statistics and TOC
    /// checks all need the text; copying it from the editor each time is expensive on large
    /// documents and can briefly double memory. Any edit invalidates the cache.
    /// </summary>
    private string GetEditorTextSnapshot()
    {
        if (!_snapshotValid)
        {
            _snapshotText = _editor.Text;
            _snapshotValid = true;
        }

        return _snapshotText;
    }

    private void InvalidateTextSnapshot() => _snapshotValid = false;

    private void WireEditorEvents()
    {
        _editor.TextChanged += OnEditorTextChanged;
        _editor.TextArea.Caret.PositionChanged += OnCaretPositionChanged;
        _editor.TextArea.LostFocus += OnEditorLostFocus;
        _editor.TextArea.TextEntered += OnTextEntered;
        _editor.TextArea.TextView.LayoutUpdated += OnEditorLayoutUpdated;
        _editor.TextArea.SelectionChanged += (_, _) => UpdateContextToolbar();
        _editor.AddHandler(KeyDownEvent, OnEditorKeyDown, RoutingStrategies.Tunnel);
        _scrollSyncTimer.Tick += (_, _) =>
        {
            _scrollSyncTimer.Stop();
            SyncPreviewToEditor();
        };

        _previewList.AddHandler(PointerPressedEvent, OnPreviewPointerPressed, RoutingStrategies.Tunnel);
        _previewList.AddHandler(PointerMovedEvent, OnPreviewPointerMoved, RoutingStrategies.Tunnel);
        _previewList.AddHandler(PointerReleasedEvent, OnPreviewPointerReleased, RoutingStrategies.Tunnel);
        _previewList.AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        _previewList.SelectionChanged += (_, _) =>
        {
            // The preview is read-only; a click should not leave a selected row.
            if (_previewList.SelectedIndex >= 0)
            {
                _previewList.SelectedIndex = -1;
            }
        };
    }

    private void AttachScrollViewers()
    {
        if (_editorScrollViewer is null)
        {
            _editorScrollViewer = _editor.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (_editorScrollViewer is not null)
            {
                _editorScrollViewer.PropertyChanged += OnEditorScrollViewerChanged;
            }
        }

        if (_previewScrollViewer is null)
        {
            _previewScrollViewer = _previewList.GetVisualDescendants().OfType<ScrollViewer>().FirstOrDefault();
            if (_previewScrollViewer is not null)
            {
                _previewScrollViewer.PropertyChanged += OnPreviewScrollViewerChanged;
                UpdateReadingProgress();
            }
        }
    }

    private void OnEditorScrollViewerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ScrollViewer.OffsetProperty || _viewMode == ViewEdit)
        {
            return;
        }

        _scrollSyncTimer.Stop();
        _scrollSyncTimer.Start();
        Dispatcher.UIThread.Post(UpdateActiveOutlineFromViewport, DispatcherPriority.Background);
    }

    private void OnPreviewScrollViewerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != ScrollViewer.OffsetProperty)
        {
            return;
        }

        if (DateTime.UtcNow < _previewProgrammaticScrollUntil)
        {
            UpdateReadingProgress();
            return;
        }

        UpdateReadingProgress();
        MarkPreviewUserScroll();
    }

    private void MarkPreviewUserScroll()
    {
        _previewUserScrolling = true;
        _previewScrollUntil = DateTime.UtcNow.AddMilliseconds(1500);
    }

    private void OnPreviewPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        _previewPointerDown = true;
        MarkPreviewUserScroll();
        if (e.GetCurrentPoint(_previewList).Properties.IsLeftButtonPressed)
        {
            BeginPreviewSelection(e);
        }
    }

    private void OnPreviewPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        _previewPointerDown = false;
        MarkPreviewUserScroll();
        EndPreviewSelection(e);
    }

    internal void MarkPreviewUserScrollForTest() => MarkPreviewUserScroll();

    private async Task ParseAndRenderAsync(bool immediate = false, bool benchmark = false)
    {
        // A debounce tick, a language change and an open can all land here; without this guard
        // a 1 MB document gets parsed twice for one visible result.
        if (!immediate && !benchmark && !_previewDirty)
        {
            return;
        }

        Profile.Mark("parse-start");
        var text = GetEditorTextSnapshot();
        var generation = ++_generation;
        _parseCancellation?.Cancel();
        _parseCancellation?.Dispose();
        var cancellation = new CancellationTokenSource();
        _parseCancellation = cancellation;

        BlockDocument document;
        DocumentStatistics stats;
        try
        {
            (document, stats) = await Task.Run(() =>
            {
                var parsed = ParseHookForTest is { } hook
                    ? hook(text, cancellation.Token)
                    : _parser.Parse(text, cancellation.Token);
                var computed = DocumentStatistics.Compute(text);
                return (parsed, computed);
            }, cancellation.Token);
            Profile.Mark("parse-returned");
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception exception)
        {
            SetStatusMessage(exception.Message, success: false);
            return;
        }

        if (cancellation.IsCancellationRequested || generation != _generation)
        {
            return;
        }

        ApplyDocument(document);
        ApplyStatistics(stats);
        _previewDirty = false;
        Profile.Mark("applied");
        AutoUpdateTableOfContents();

        if (benchmark || _pendingBenchmarkMark)
        {
            _pendingBenchmarkMark = false;
            Dispatcher.UIThread.Post(
                () => _services.Benchmark.MarkFirstScreen(document.ParseMilliseconds, document.Blocks.Count),
                DispatcherPriority.Background);
        }
    }

    private void ApplyDocument(BlockDocument document)
    {
        ResetPreviewSelection();
        _previewContext = CreatePreviewContext();
        var patch = BlockDiff.Compute(_document, document);
        var rebuildAll = patch.PrefixCount == 0 && patch.RemovedCount == _blocks.Count;
        if (rebuildAll)
        {
            _previewList.ItemsSource = null;
            _blocks.Clear();
            foreach (var block in document.Blocks)
            {
                _blocks.Add(block);
            }

            _previewList.ItemsSource = _blocks;
        }
        else if (!patch.IsEmpty || _blocks.Count == 0)
        {
            for (var i = 0; i < patch.RemovedCount; i++)
            {
                _blocks.RemoveAt(patch.PrefixCount);
            }

            for (var i = 0; i < patch.AddedCount; i++)
            {
                _blocks.Insert(patch.PrefixCount + i, document.Blocks[patch.PrefixCount + i]);
            }
        }

        _document = document;
        Profile.Mark("blocks-assigned");
        UpdateOutline();
        Profile.Mark("outline-done");
        UpdatePreviewEmptyState();
        Profile.Mark("stats-done");
        RefreshStatus();

        if (_services.Benchmark.Mode is BenchmarkMode.Startup or BenchmarkMode.Render && !_pendingBenchmarkMark)
        {
            _pendingBenchmarkMark = true;
        }
    }

    private void UpdatePreviewEmptyState()
    {
        if (_previewEmpty is null)
        {
            return;
        }

        _previewEmpty.IsVisible = _blocks.Count == 0;
        if (_previewEmptyText is not null)
        {
            _previewEmptyText.Text = _path is null && _editor.Document.TextLength == 0
                ? _services.Localization.T("L.NoDocument")
                : _services.Localization.T("L.EmptyPreview");
        }
    }

    private void UpdateOutline()
    {
        if (_outlineList is null)
        {
            return;
        }

        _suppressOutlineSelection = true;
        _outlineList.ItemsSource = null;
        _outline.Clear();
        foreach (var item in _document.Outline)
        {
            _outline.Add(item);
        }

        _outlineList.ItemsSource = _outline;
        _suppressOutlineSelection = false;
        UpdateOutlineVisibility();
    }

    private void RebuildPreview()
    {
        if (_previewList is null)
        {
            return;
        }

        ResetPreviewSelection();
        _previewContext = CreatePreviewContext();
        _previewList.SelectedIndex = -1;
        var snapshot = _blocks.ToArray();
        _blocks.Clear();
        foreach (var block in snapshot)
        {
            _blocks.Add(block);
        }

        UpdatePreviewEmptyState();
    }

    private void OnEditorTextChanged(object? sender, EventArgs e)
    {
        InvalidateTextSnapshot();
        // Any edit makes an in-flight parse stale immediately, not only once the debounce
        // timer fires. Otherwise a parse that finishes during typing can apply old blocks
        // and clear _previewDirty, leaving the preview stuck on stale content.
        _generation++;
        _parseCancellation?.Cancel();

        if (_suppressEditorEvents || _loadingDocument)
        {
            return;
        }

        if (!_dirty)
        {
            _dirty = true;
            _editor.IsModified = true;
            UpdateChrome();
        }

        UpdateEditorVisibility();
        _previewDirty = true;
        _previewDebounce.Stop();
        _previewDebounce.Start();
        if (_services.Settings.AutoSave)
        {
            _autoSaveTimer.Stop();
            _autoSaveTimer.Start();
        }
        _statsTimer.Stop();
        _statsTimer.Start();
        RefreshStatus();
    }

    private void OnCaretPositionChanged(object? sender, EventArgs e)
    {
        _lastCaretLine = Math.Max(1, _editor.TextArea.Caret.Line);
        _lastCaretColumn = Math.Max(1, _editor.TextArea.Caret.Column);
        if (_lineColText is not null)
        {
            _lineColText.Text = _services.Localization.Format("L.LineColumn", _lastCaretLine, _lastCaretColumn);
        }

        UpdateActiveOutline(_editor.CaretOffset);
        UpdateFocusParagraph();
        UpdateContextToolbar();
        if (_focusMode && _services.Settings.TypewriterScroll)
        {
            Dispatcher.UIThread.Post(CenterCaretLine, DispatcherPriority.Loaded);
        }
    }

    private void UpdateActiveOutline(int offset)
    {
        if (_outline.Count == 0)
        {
            return;
        }

        var active = -1;
        for (var i = 0; i < _outline.Count; i++)
        {
            if (_outline[i].Start <= offset)
            {
                active = i;
            }
            else
            {
                break;
            }
        }

        if (active >= 0 && _outlineList.SelectedIndex != active)
        {
            _suppressOutlineSelection = true;
            _outlineList.SelectedIndex = active;
            _suppressOutlineSelection = false;
        }
    }

    private void UpdateActiveOutlineFromViewport()
    {
        if (_outline.Count == 0)
        {
            return;
        }

        try
        {
            var textView = _editor.TextArea.TextView;
            if (textView.VisualLines.Count == 0)
            {
                return;
            }

            var line = textView.VisualLines[0].FirstDocumentLine;
            UpdateActiveOutline(line.Offset);
        }
        catch
        {
            // A transient layout state must not break scrolling.
        }
    }

    private void UpdateReadingProgress()
    {
        if (_readingProgressText is null || _previewScrollViewer is null)
        {
            return;
        }

        var scrollable = _previewScrollViewer.Extent.Height - _previewScrollViewer.Viewport.Height;
        var percent = scrollable <= 1
            ? 100
            : Math.Clamp(_previewScrollViewer.Offset.Y / scrollable * 100, 0, 100);
        _readingProgressText.Text = _services.Localization.Format(
            "L.ReadingProgressFormat",
            (int)Math.Round(percent));
    }

    private void UpdateFocusParagraph()
    {
        if (_paragraphRenderer is null)
        {
            return;
        }

        var enabled = _focusMode && _viewMode != ViewPreview && _editor.Document.TextLength > 0;
        if (!enabled)
        {
            if (_paragraphRenderer.Enabled)
            {
                _paragraphRenderer.Enabled = false;
                _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
            }

            return;
        }

        var document = _editor.Document;
        var line = document.GetLineByOffset(Math.Clamp(_editor.CaretOffset, 0, document.TextLength));
        var first = line.LineNumber;
        var last = line.LineNumber;
        while (first > 1 && !string.IsNullOrWhiteSpace(document.GetText(document.GetLineByNumber(first - 1))))
        {
            first--;
        }

        while (last < document.LineCount && !string.IsNullOrWhiteSpace(document.GetText(document.GetLineByNumber(last + 1))))
        {
            last++;
        }

        _paragraphRenderer.FirstLine = first;
        _paragraphRenderer.LastLine = last;
        _paragraphRenderer.Enabled = true;
        _editor.TextArea.TextView.InvalidateLayer(KnownLayer.Background);
    }

    private void CenterCaretLine()
    {
        if (_editorScrollViewer is null || !_editor.TextArea.TextView.VisualLinesValid)
        {
            return;
        }

        try
        {
            var caretLine = _editor.TextArea.Caret.Line;
            foreach (var visualLine in _editor.TextArea.TextView.VisualLines)
            {
                if (caretLine < visualLine.FirstDocumentLine.LineNumber ||
                    caretLine > visualLine.LastDocumentLine.LineNumber)
                {
                    continue;
                }

                var viewport = _editorScrollViewer.Viewport.Height;
                var target = visualLine.VisualTop - Math.Max(0, (viewport - visualLine.Height) / 2);
                _editorScrollViewer.Offset = new Vector(_editorScrollViewer.Offset.X, Math.Max(0, target));
                return;
            }
        }
        catch
        {
            // Layout may not have produced visual lines yet.
        }
    }

    private void OnEditorLayoutUpdated(object? sender, EventArgs e)
    {
        UpdatePreeditPosition();
        AttachScrollViewers();
    }

    private void OnEditorLostFocus(object? sender, FocusChangedEventArgs e)
    {
        _preedit.Clear();
        _preeditText.IsVisible = false;
    }

    private void OnTextEntered(object? sender, TextInputEventArgs e)
    {
        // The committed text is in the document now; drop the underlined preview.
        _preeditText.IsVisible = false;
        if (e.Text == "/")
        {
            OnSlashTyped();
        }
    }

    private void OnPreeditChanged(string text)
    {
        if (_preeditText is null)
        {
            return;
        }

        _preeditText.FontSize = _editor.FontSize;
        _preeditText.Text = text;
        _preeditText.IsVisible = text.Length > 0;
        UpdatePreeditPosition();
    }

    private void UpdatePreeditPosition()
    {
        if (_preeditText is null || !_preeditText.IsVisible)
        {
            return;
        }

        Rect rect;
        var client = _preedit.Client;
        if (client is not null)
        {
            rect = client.BaseCursorRectangle;
        }
        else
        {
            rect = _editor.TextArea.Caret.CalculateCaretRectangle();
        }

        var origin = _editor.TextArea.TranslatePoint(new Point(0, 0), _preeditCanvas);
        if (origin is not { } point)
        {
            return;
        }

        Canvas.SetLeft(_preeditText, point.X + rect.X);
        Canvas.SetTop(_preeditText, point.Y + rect.Y);
    }

    internal void ShowPreeditForTest(string text) => OnPreeditChanged(text);

    internal Button ThemeButtonForTest => _themeButton;

    internal ScrollViewer? EditorScrollViewerForTest => _editorScrollViewer;

    internal ScrollViewer? PreviewScrollViewerForTest => _previewScrollViewer;

    private void SyncPreviewToEditor()
    {
        if (_viewMode == ViewEdit || _blocks.Count == 0 || _document.Blocks.Count == 0)
        {
            return;
        }

        if (_previewPointerDown || (_previewUserScrolling && DateTime.UtcNow < _previewScrollUntil))
        {
            return;
        }

        try
        {
            var textView = _editor.TextArea.TextView;
            var lineNumber = textView.VisualLines.Count > 0
                ? textView.VisualLines[0].FirstDocumentLine.LineNumber
                : _editor.TextArea.Caret.Line;
            lineNumber = Math.Clamp(lineNumber, 1, _editor.Document.LineCount);
            var offset = _editor.Document.GetLineByNumber(lineNumber).Offset;
            ScrollPreviewToOffset(offset);
        }
        catch
        {
            // Scroll sync is a nicety; a transient layout state must not throw.
        }
    }

    private void ScrollPreviewToOffset(int offset)
    {
        if (_document.Blocks.Count == 0)
        {
            return;
        }

        var index = 0;
        for (var i = 0; i < _document.Blocks.Count; i++)
        {
            if (_document.Blocks[i].Start <= offset)
            {
                index = i;
            }
            else
            {
                break;
            }
        }

        if (index < 0 || index >= _blocks.Count)
        {
            return;
        }

        _previewProgrammaticScrollUntil = DateTime.UtcNow.AddMilliseconds(350);
        _previewList.ScrollIntoView(index);
        Dispatcher.UIThread.Post(() => AlignPreviewItemTop(index), DispatcherPriority.Loaded);
    }

    private void AlignPreviewItemTop(int index)
    {
        if (_previewScrollViewer is null || index < 0 || index >= _blocks.Count)
        {
            return;
        }

        // A sync can be posted just before the user grabs the scrollbar. Do not let
        // that queued alignment yank the preview away from them.
        if (_previewPointerDown || (_previewUserScrolling && DateTime.UtcNow < _previewScrollUntil))
        {
            return;
        }

        var container = _previewList.ContainerFromIndex(index);
        if (container is null)
        {
            return;
        }

        var position = container.TranslatePoint(new Point(0, 0), _previewScrollViewer);
        if (position is null)
        {
            return;
        }

        var target = _previewScrollViewer.Offset.Y + position.Value.Y - 32;
        _previewProgrammaticScrollUntil = DateTime.UtcNow.AddMilliseconds(350);
        _previewScrollViewer.Offset = new Vector(
            _previewScrollViewer.Offset.X,
            Math.Max(0, target));
    }

    private void SetViewMode(int mode, bool persist = true)
    {
        _viewMode = Math.Clamp(mode, ViewEdit, ViewPreview);
        ApplyViewLayout();
        UpdateContextToolbar();
        UpdateChrome();
        if (persist)
        {
            _services.Settings.SplitRatio = _splitRatio;
            _services.SaveSettings();
        }

        if (_viewMode != ViewPreview)
        {
            _editor.Focus();
        }

        if (_viewMode != ViewEdit)
        {
            AttachScrollViewers();
            Dispatcher.UIThread.Post(SyncPreviewToEditor, DispatcherPriority.Loaded);
        }
    }

    private void ApplyViewLayout()
    {
        if (_contentGrid is null)
        {
            return;
        }

        _editorHost.IsVisible = _viewMode != ViewPreview;
        _previewHost.IsVisible = _viewMode != ViewEdit;
        _splitHandle.IsVisible = _viewMode == ViewSplit && !_focusMode;
        if (_formatBar is not null)
        {
            _formatBar.IsVisible = _viewMode != ViewPreview;
        }

        switch (_viewMode)
        {
            case ViewEdit:
                _contentGrid.ColumnDefinitions[0].Width = new GridLength(1, GridUnitType.Star);
                _contentGrid.ColumnDefinitions[1].Width = new GridLength(0);
                _contentGrid.ColumnDefinitions[2].Width = new GridLength(0);
                break;
            case ViewPreview:
                _contentGrid.ColumnDefinitions[0].Width = new GridLength(0);
                _contentGrid.ColumnDefinitions[1].Width = new GridLength(0);
                _contentGrid.ColumnDefinitions[2].Width = new GridLength(1, GridUnitType.Star);
                break;
            default:
                _contentGrid.ColumnDefinitions[0].Width = new GridLength(_splitRatio, GridUnitType.Star);
                _contentGrid.ColumnDefinitions[1].Width = new GridLength(8);
                _contentGrid.ColumnDefinitions[2].Width = new GridLength(1 - _splitRatio, GridUnitType.Star);
                break;
        }
    }

    private void SetSplitRatio(double ratio)
    {
        _splitRatio = Math.Clamp(ratio, 0.25, 0.75);
        _services.Settings.SplitRatio = _splitRatio;
        if (_viewMode == ViewSplit)
        {
            ApplyViewLayout();
        }
    }

    private void OnSplitPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(_splitHandle).Properties.IsLeftButtonPressed)
        {
            _splitDragging = true;
            e.Pointer.Capture(_splitHandle);
            e.Handled = true;
        }
    }

    private void OnSplitPointerMoved(object? sender, PointerEventArgs e)
    {
        if (!_splitDragging)
        {
            return;
        }

        var width = _contentGrid.Bounds.Width - 8;
        if (width <= 0)
        {
            return;
        }

        var x = e.GetPosition(_contentGrid).X;
        SetSplitRatio(x / width);
    }

    private void OnSplitPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (!_splitDragging)
        {
            return;
        }

        _splitDragging = false;
        e.Pointer.Capture(null);
        _services.Settings.SplitRatio = _splitRatio;
        _services.SaveSettings();
    }

    private void ToggleFocusMode()
    {
        if (_path is null)
        {
            return;
        }

        _focusMode = !_focusMode;
        _titleBar.IsVisible = !_focusMode;
        if (_tabStripHost is not null)
        {
            _tabStripHost.IsVisible = !_focusMode;
        }
        _statusBar.IsVisible = !_focusMode;
        _rootGrid.RowDefinitions[0].Height = _focusMode ? new GridLength(0) : new GridLength(54);
        _rootGrid.RowDefinitions[1].Height = _focusMode ? new GridLength(0) : new GridLength(40);
        _rootGrid.RowDefinitions[3].Height = _focusMode ? new GridLength(0) : new GridLength(30);
        ApplySidebarLayout();
        _splitHandle.IsVisible = _viewMode == ViewSplit;
        ApplyViewLayout();
        UpdateResponsiveLayout();
        UpdateFocusParagraph();
        if (_focusMode && _services.Settings.TypewriterScroll)
        {
            Dispatcher.UIThread.Post(CenterCaretLine, DispatcherPriority.Loaded);
        }
        RefreshStatus();
        if (!_focusMode)
        {
            _editor.Focus();
        }
    }

    private void ToggleTheme()
    {
        var next = _services.Theme.IsDark ? ThemeService.LightMode : ThemeService.DarkMode;
        _services.SetTheme(next);
    }

    private void UpdateThemeIcon()
    {
        var key = _services.Theme.IsDark ? "IconSun" : "IconMoon";
        _themeButton.Content = CreateIcon(key, 17, "InkSecondary");
    }

    private void ToggleLanguage()
    {
        var next = _services.Localization.Language == LocalizationService.ChineseSimplified
            ? LocalizationService.English
            : LocalizationService.ChineseSimplified;
        _services.SetLanguage(next);
        UpdateChrome();
        RebuildPreview();
    }

    private void RefreshShellTheme()
    {
        var editorBackground = ThemeResources.Brush("EditorBackground", Color.Parse("#EAE5DC"));
        var border = ThemeResources.Brush("Border", Color.Parse("#E0D9CD"));
        var inkSecondary = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C"));
        var inkTertiary = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A"));

        _editorHost.Background = editorBackground;
        _editorHost.BorderBrush = border;
        _previewHost.Background = ThemeResources.Brush("PreviewBackground", Color.Parse("#FBFDFF"));
        _previewHost.BorderBrush = border;
        _splitLine.Background = border;
        _emptyState.Background = ThemeResources.Brush("Surface", Color.Parse("#FFFFFF"));
        _emptyHint.Foreground = inkSecondary;
        _emptyShortcut.Foreground = inkTertiary;
        _previewEmptyText.Foreground = inkTertiary;
        _folderNameText.Foreground = inkSecondary;
        _folderPathText.Foreground = inkTertiary;
        _readingProgressText.Foreground = inkTertiary;
        _startRecentEmpty.Foreground = inkTertiary;
        _statusText.Foreground = inkSecondary;
        _pathText.Foreground = inkTertiary;
        _lineColText.Foreground = inkTertiary;
        _wordsText.Foreground = inkTertiary;
        _charsText.Foreground = inkTertiary;
        _encodingText.Foreground = inkTertiary;
        _newlineText.Foreground = inkTertiary;
        _viewText.Foreground = inkTertiary;
        _dropOverlay.BorderBrush = ThemeResources.Brush("BorderStrong", Color.Parse("#C7BEB0"));
        _dropOverlay.Background = new SolidColorBrush(Color.FromArgb(0x14, 0x34, 0x73, 0xF2));
        _dropText.Foreground = ThemeResources.Brush("Ink", Color.Parse("#17263B"));
        UpdateContextToolbar();
        UpdateSegmentStates();
        RefreshStatus();
    }

    private void OnSettingsChanged(object? sender, EventArgs e)
    {
        if (_services.Settings.AutoSave)
        {
            _autoSaveTimer.Start();
        }
        else
        {
            _autoSaveTimer.Stop();
        }

        ApplySettingsToEditor();
        if (_renderedWrapCodeBlocks != _services.Settings.WrapCodeBlocks)
        {
            RebuildPreview();
        }

        UpdateChrome();
        UpdateResponsiveLayout();
    }
}
