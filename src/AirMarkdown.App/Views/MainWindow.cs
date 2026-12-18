using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using AirMarkdown.App.Editing;
using AirMarkdown.App.Preview;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;
using AvaloniaEdit;

namespace AirMarkdown.App.Views;

/// <summary>
/// The shell: title bar, sidebar, editor, preview and status bar. State lives in this
/// class; the view is built in code so no binding reflection is needed at runtime.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly AppServices _services;
    private readonly CommandLineOptions _options;
    private readonly MarkdownParser _parser;
    private readonly ObservableCollection<MarkdownBlock> _blocks = [];
    private readonly ObservableCollection<FolderEntry> _folderEntries = [];
    private readonly ObservableCollection<OutlineItem> _outline = [];

    private readonly DispatcherTimer _previewDebounce;
    private readonly DispatcherTimer _draftTimer;
    private readonly DispatcherTimer _statusTimer;
    private readonly DispatcherTimer _statsTimer;
    private readonly DispatcherTimer _autoSaveTimer;

    private CancellationTokenSource? _parseCancellation;
    private CancellationTokenSource? _folderCancellation;
    private int _generation;
    private BlockDocument _document = BlockDocument.Empty;
    private string? _path;
    private string? _folder;
    private TextEncodingKind _encoding = TextEncodingKind.Utf8;
    private string _newline = NewlineText.Lf;
    private DateTime _lastWriteUtc;
    private long _fileLength;
    private bool _dirty;
    private bool _readOnly;
    private bool _tooLarge;
    private bool _loadingDocument;
    private bool _allowClose;
    private bool _isClosing;
    private bool _closePromptOpen;
    private bool _externalPromptOpen;
    private bool _draftSaving;
    private bool _suppressFileSelection;
    private bool _suppressEditorEvents;
    private bool _previewUserScrolling;
    private DateTime _previewScrollUntil;
    private DateTime _ignoredExternalWrite;
    private long _ignoredExternalLength = -1;
    private int _viewMode = ViewSplit;
    private double _splitRatio = 0.5;
    private bool _focusMode;
    private int _sidebarMode;
    private DraftRecord? _lastDraft;
    private bool _startupCompleted;
    private int _lastCaretLine = 1;
    private int _lastCaretColumn = 1;
    private string _statusMessage = string.Empty;
    private DateTime _statusMessageUntil;

    private const int ViewEdit = 0;
    private const int ViewSplit = 1;
    private const int ViewPreview = 2;

    /// <summary>Documents above this many characters open without word wrap.</summary>
    private const int WordWrapCharacterLimit = 1_000_000;

    public MainWindow(AppServices services, CommandLineOptions options)
    {
        _services = services;
        _options = options;
        _parser = services.Parser;
        foreach (var folder in services.Settings.ExpandedFolders)
        {
            _expandedFolders.Add(folder);
        }

        _splitRatio = Math.Clamp(services.Settings.SplitRatio, 0.25, 0.75);

        _previewDebounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _previewDebounce.Tick += OnPreviewDebounceTick;
        _draftTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _draftTimer.Tick += OnDraftTimerTick;
        _statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
        _statusTimer.Tick += OnStatusTimerTick;
        _statsTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _statsTimer.Tick += OnStatsTimerTick;
        _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1600) };
        _autoSaveTimer.Tick += OnAutoSaveTimerTick;

        StartupTrace.Mark("window-ctor");
        ConfigureWindowChrome();
        SetWindowIcon();
        Width = services.Settings.WindowWidth;
        Height = services.Settings.WindowHeight;
        MinWidth = 720;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Title = "AirMarkdown";
        Classes.Add("shell");

        BuildUi();
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        WireEditorEvents();
        ApplySettingsToEditor();
        SetSidebarMode(0);
        SetViewMode(ViewSplit, persist: false);
        AddTab();
        UpdateTabStrip();
        UpdateChrome();
        UpdateThemeIcon();
        UpdateEditorVisibility();

        Opened += OnOpened;
        Closing += OnClosing;
        Activated += OnActivated;
        _services.Localization.LanguageChanged += OnLanguageChanged;
        _services.Theme.Changed += OnThemeChanged;
        _services.ForwardPathsRequested += OnForwardPathsRequested;
        _services.SettingsChanged += OnSettingsChanged;
        ConfigureDragAndDrop();
        StartWatching();
        SizeChanged += (_, _) =>
        {
            HoverTip.Hide();
            UpdateResponsiveLayout();
        };
        UpdateResponsiveLayout();

        _draftTimer.Start();
        _statsTimer.Start();
        if (_services.Settings.AutoSave)
        {
            _autoSaveTimer.Start();
        }
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        StartupTrace.Mark("opened");
        Profile.Mark("opened");
        _services.Benchmark.MarkWindowShown();

        if (_services.Settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }

        _ = InitializeAsync();
        StartSmokeDriverIfRequested();
    }

    private async Task InitializeAsync()
    {
        try
        {
            Profile.Mark("init-start");
            var options = _options;
            if (options.ShowHelp)
            {
                await HelpWindow.ShowAsync(this, _services);
            }

            if (options.TargetPath is { } target)
            {
                if (Directory.Exists(target))
                {
                    await OpenFolderAsync(target);
                }
                else if (File.Exists(target))
                {
                    await OpenFileAsync(target, checkUnsaved: false);
                }
                else
                {
                    await ShowMessageAsync("L.OpenFailed", _services.Localization.Format("L.FileMissing", target));
                }
            }
            else
            {
                var restored = _services.Settings.RestoreLastFile && await RestoreSessionAsync();
                if (!restored &&
                    _services.Settings.RestoreLastFile &&
                    _services.Settings.LastFile is { } lastFile &&
                    File.Exists(lastFile))
                {
                    await OpenFileAsync(lastFile, checkUnsaved: false);
                }
                else if (!restored &&
                         _services.Settings.LastFolder is { } lastFolder &&
                         Directory.Exists(lastFolder))
                {
                    await OpenFolderAsync(lastFolder);
                }
            }

            await OfferDraftRecoveryAsync();

            _startupCompleted = true;

            if (_services.Benchmark.Mode == BenchmarkMode.Startup && _path is null)
            {
                Dispatcher.UIThread.Post(
                    () => _services.Benchmark.MarkFirstScreen(0, 0),
                    DispatcherPriority.Background);
            }

            if (_path is not null)
            {
                _editor.Focus();
            }
        }
        catch (Exception exception)
        {
            await ShowMessageAsync("L.OpenFailed", exception.Message);
        }
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        _isClosing = true;
        CaptureActiveTab();
        PersistWindowSettings();
        if (_allowClose || !_tabs.Any(tab => tab.Dirty))
        {
            foreach (var tab in _tabs)
            {
                if (!tab.Dirty && tab.Draft is not null)
                {
                    _services.Drafts.Delete(tab.Draft);
                    tab.Draft = null;
                }
            }

            return;
        }

        e.Cancel = true;
        if (_closePromptOpen)
        {
            return;
        }

        _closePromptOpen = true;
        _ = HandleCloseRequestAsync();
    }

    private async Task HandleCloseRequestAsync()
    {
        try
        {
            // Every tab with unsaved text gets its own chance to save.
            foreach (var tab in _tabs.ToArray())
            {
                if (!tab.Dirty)
                {
                    continue;
                }

                await ActivateTabAsync(tab);
                var choice = await UnsavedChangesDialog.ShowAsync(this, _services, closeMode: true);
                switch (choice)
                {
                    case UnsavedChoice.Save:
                        if (!await SaveAsync(saveAs: false))
                        {
                            return;
                        }

                        break;
                    case UnsavedChoice.Discard:
                        DeleteCurrentDraft();
                        tab.Dirty = false;
                        _dirty = false;
                        break;
                    case UnsavedChoice.Cancel:
                        return;
                }
            }

            _allowClose = true;
            Close();
        }
        finally
        {
            _closePromptOpen = false;
            if (!_allowClose)
            {
                _isClosing = false;
            }
        }
    }

    private async void OnActivated(object? sender, EventArgs e)
    {
        if (_isClosing || !_startupCompleted || _path is null || _loadingDocument || _externalPromptOpen || _dirty)
        {
            return;
        }

        if (!HasFileChangedOnDisk())
        {
            return;
        }

        if (_lastWriteUtc == _ignoredExternalWrite && _fileLength == _ignoredExternalLength)
        {
            return;
        }

        await HandleExternalChangeAsync();
    }

    private bool HasFileChangedOnDisk()
    {
        if (_path is null || _tooLarge)
        {
            return false;
        }

        try
        {
            var info = new FileInfo(_path);
            return !info.Exists || info.Length != _fileLength || info.LastWriteTimeUtc != _lastWriteUtc;
        }
        catch
        {
            return true;
        }
    }

    private void PersistWindowSettings()
    {
        _services.Settings.WindowMaximized = WindowState == WindowState.Maximized;
        if (WindowState == WindowState.Normal)
        {
            _services.Settings.WindowWidth = Width;
            _services.Settings.WindowHeight = Height;
        }

        _services.Settings.SplitRatio = _splitRatio;
        PersistSession();
        PersistExpandedFolders();
        _services.SaveSettings();
    }

    private void OnForwardPathsRequested(object? sender, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            Activate();
            return;
        }

        var path = paths[0];
        if (Directory.Exists(path))
        {
            _ = OpenFolderAsync(path);
        }
        else
        {
            _ = OpenPathWithPromptAsync(path);
        }

        Activate();
    }

    public void ForwardPaths(IReadOnlyList<string> paths) => OnForwardPathsRequested(this, paths);

    public void OnLanguageChanged(object? sender, EventArgs e)
    {
        UpdateChrome();
        RefreshStatus();
        RebuildPreview();
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        // Theme changes come from a button click or a platform color notification.
        // Rebuilding the preview and replacing brushes inside that event can re-enter
        // Avalonia's layout/resource update; do it after the current input turn.
        Dispatcher.UIThread.Post(ApplyThemeChange, DispatcherPriority.Background);
    }

    private void ApplyThemeChange()
    {
        try
        {
            RefreshShellTheme();
            ApplyEditorTheme();
            UpdateThemeIcon();
            RebuildPreview();
        }
        catch (Exception exception)
        {
            CrashLog.Write("theme-change", exception);
        }
    }

    private void OnPreviewDebounceTick(object? sender, EventArgs e)
    {
        _previewDebounce.Stop();
        _ = ParseAndRenderAsync();
    }

    private void OnDraftTimerTick(object? sender, EventArgs e)
    {
        if (_dirty && !_tooLarge && !_loadingDocument && !_draftSaving)
        {
            _ = SaveDraftAsync();
        }
    }

    private void OnAutoSaveTimerTick(object? sender, EventArgs e)
    {
        _autoSaveTimer.Stop();
        if (!_services.Settings.AutoSave ||
            !_dirty ||
            _path is null ||
            _readOnly ||
            _tooLarge ||
            _saving ||
            _loadingDocument)
        {
            return;
        }

        if (HasFileChangedOnDisk())
        {
            // Never overwrite a file that changed outside the editor silently.
            return;
        }

        _ = AutoSaveAsync();
    }

    private async Task AutoSaveAsync()
    {
        if (!await SaveAsync(saveAs: false))
        {
            return;
        }

        if (_services.Settings.AutoSave)
        {
            SetStatusMessage(_services.Localization.T("L.AutoSaved"), success: true);
        }
    }

    private void OnStatusTimerTick(object? sender, EventArgs e)
    {
        _statusTimer.Stop();
        _statusMessage = string.Empty;
        UpdateStatusMessage();
    }

    private void OnStatsTimerTick(object? sender, EventArgs e)
    {
        _statsTimer.Stop();
        _ = RefreshStatisticsAsync();
    }

    private void ApplySettingsToEditor()
    {
        _editor.ShowLineNumbers = _services.Settings.ShowLineNumbers;
        _editor.Padding = new Thickness(_services.Settings.ShowLineNumbers ? 8 : 20, 10, 20, 40);
        ApplyWordWrap();
        _editor.FontSize = _services.Settings.EditorFontSize;
        _editor.Options.LineHeightFactor = _services.Settings.EditorLineHeight;
        if (_preeditText is not null)
        {
            _preeditText.FontSize = _services.Settings.EditorFontSize;
        }

        if (_readingProgressText is not null)
        {
            _readingProgressText.IsVisible = _services.Settings.ShowReadingProgress;
        }

        ApplyEditorTheme();
    }

    /// <summary>
    /// Word wrap is the expensive part of laying out a big document: every line has to be
    /// measured with the full width. Above the limit the editor keeps the vertical scrollbar
    /// and wraps nothing, which is what the user needs to keep typing at all.
    /// </summary>
    private void ApplyWordWrap()
    {
        var wrap = _services.Settings.WordWrap && _editor.Document.TextLength <= WordWrapCharacterLimit;
        _editor.WordWrap = wrap;
        _editor.HorizontalScrollBarVisibility = wrap
            ? Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            : Avalonia.Controls.Primitives.ScrollBarVisibility.Auto;
    }

    private void ApplyEditorTheme()
    {
        MarkdownHighlighting.Apply(_editor, _services.Theme.IsDark);
        if (_paragraphRenderer is not null)
        {
            _paragraphRenderer.Background = ThemeResources.Brush("CoralSoft", Color.Parse("#E7F0FF"));
        }

        var ink = ThemeResources.Brush("Ink", Color.Parse("#1D232C"));
        _editor.Foreground = ink;
        _editor.TextArea.Foreground = ink;
        _editor.TextArea.CaretBrush = ink;
        _editor.TextArea.SelectionBrush = ThemeResources.Brush("Selection", Color.FromArgb(0x44, 0xE3, 0x56, 0x3B));
        _editor.TextArea.SelectionForeground = null;
        _preeditText.Foreground = ink;
        _preeditText.Background = ThemeResources.Brush("EditorBackground", Color.Parse("#EAE5DC"));
    }

    private void UpdateChrome()
    {
        var localization = _services.Localization;
        var name = _path is null ? localization.T("L.Untitled") : Path.GetFileName(_path);
        var dirtyMark = _dirty ? " •" : string.Empty;
        Title = $"{name}{dirtyMark} — AirMarkdown";
        _folderNameText.Text = _folder is null
            ? localization.T("L.NoFolder")
            : Path.GetFileName(_folder) is { Length: > 0 } folderName ? folderName : _folder;
        HoverTip.Attach(_folderNameText, _folder ?? localization.T("L.NoFolder"));
        _folderPathText.Text = _folder ?? string.Empty;
        UpdateShortcutHints();

        UpdateSegmentStates();

        _viewText.Text = _viewMode switch
        {
            ViewEdit => localization.T("L.Edit"),
            ViewPreview => localization.T("L.Preview"),
            _ => localization.T("L.Split")
        };

        UpdateEditorVisibility();
        RefreshStartRecentPanel();
        UpdateStatusMessage();
        RefreshStatus();
        UpdateOutline();
        UpdateTabStrip();
        Dispatcher.UIThread.Post(UpdateReadingProgress, DispatcherPriority.Loaded);
    }

    private void UpdateEditorVisibility()
    {
        var visible = _path is not null || _editor.Document.TextLength > 0;
        _mainCard.IsVisible = visible;
        _emptyState.IsVisible = !visible;
        _editor.IsVisible = visible;
        UpdateFolderChrome();
    }

    private void UpdateResponsiveLayout()
    {
        if (_bodyGrid is null)
        {
            return;
        }

        var width = Bounds.Width > 0 ? Bounds.Width : Width;
        var compact = width < 820;
        ApplySidebarLayout();

        _commandTrigger.IsVisible = width >= 1080;
        _pathText.MaxWidth = width < 820 ? 180 : 460;
        _wordsText.IsVisible = !compact;
        _charsText.IsVisible = !compact;
        _encodingText.IsVisible = !compact;
        _newlineText.IsVisible = !compact;
        _exportButton.IsVisible = width >= 780;
        if (_readingProgressText is not null)
        {
            _readingProgressText.IsVisible = _services.Settings.ShowReadingProgress && width >= 900;
        }
    }

    private void ConfigureDragAndDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragEnterEvent, OnDragEnter, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragOverEvent, OnDragOver, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DragLeaveEvent, OnDragLeave, RoutingStrategies.Tunnel);
        AddHandler(DragDrop.DropEvent, OnDrop, RoutingStrategies.Tunnel);
    }

    private void OnDragEnter(object? sender, DragEventArgs e) => OnDragOver(sender, e);

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        if (e.DataTransfer.Contains(DataFormat.File))
        {
            e.DragEffects = DragDropEffects.Copy;
            _dropOverlay.IsVisible = true;
        }
        else
        {
            e.DragEffects = DragDropEffects.None;
            _dropOverlay.IsVisible = false;
        }

        e.Handled = true;
    }

    private void OnDragLeave(object? sender, DragEventArgs e)
    {
        _dropOverlay.IsVisible = false;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        _dropOverlay.IsVisible = false;
        e.Handled = true;

        if (!e.DataTransfer.Contains(DataFormat.File))
        {
            return;
        }

        var files = e.DataTransfer.TryGetFiles();
        if (files is null)
        {
            return;
        }

        foreach (var item in files)
        {
            var path = item.TryGetLocalPath();
            if (string.IsNullOrEmpty(path))
            {
                continue;
            }

            if (Directory.Exists(path))
            {
                await OpenFolderAsync(path);
                return;
            }

            if (File.Exists(path))
            {
                // Dropping a picture links it next to the document instead of opening it.
                if (IsImagePath(path))
                {
                    InsertImageFile(path);
                    return;
                }

                await OpenPathWithPromptAsync(path);
                return;
            }
        }
    }

    private void ConfigureWindowChrome()
    {
        if (OperatingSystem.IsWindows() &&
            Environment.GetEnvironmentVariable("AIRMARKDOWN_NATIVE_TITLEBAR") != "1")
        {
            WindowDecorations = Avalonia.Controls.WindowDecorations.BorderOnly;
            ExtendClientAreaToDecorationsHint = true;
            ExtendClientAreaTitleBarHeightHint = 44;
        }
        else
        {
            WindowDecorations = Avalonia.Controls.WindowDecorations.Full;
        }
    }

    private void SetWindowIcon()
    {
        try
        {
            using var stream = Avalonia.Platform.AssetLoader.Open(
                new Uri("avares://AirMarkdown/Assets/airmarkdown.png"));
            Icon = new WindowIcon(stream);
        }
        catch
        {
            // The icon is cosmetic; a missing asset must not stop the editor.
        }
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty)
        {
            UpdateMaximizeIcon();
        }
    }
}
