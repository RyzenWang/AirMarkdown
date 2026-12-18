using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AvaloniaEdit.Document;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    /// <summary>
    /// One open document. The document itself lives here so each tab keeps its own undo
    /// stack; the window fields (path, dirty, encoding…) mirror whichever tab is active and
    /// are copied back into it before focus moves.
    /// </summary>
    private sealed class DocumentTab
    {
        public TextDocument Document { get; set; } = new();

        public string? Path { get; set; }

        public TextEncodingKind Encoding { get; set; } = TextEncodingKind.Utf8;

        public string Newline { get; set; } = NewlineText.Lf;

        public bool Dirty { get; set; }

        public bool ReadOnly { get; set; }

        public bool TooLarge { get; set; }

        public long FileLength { get; set; }

        public DateTime LastWriteUtc { get; set; }

        public int CaretOffset { get; set; }

        public double ScrollOffset { get; set; }

        public DraftRecord? Draft { get; set; }

        /// <summary>Text known to match the file on disk; lets a save snapshot the version being replaced.</summary>
        public string? LastSavedText { get; set; }
    }

    private readonly List<DocumentTab> _tabs = [];
    private Button _newTabButton = null!;
    private DocumentTab? _activeTab;
    private StackPanel? _tabStrip;
    private DocumentTab? _tabDragTab;
    private IPointer? _tabDragPointer;
    private Point _tabDragStart;
    private bool _tabDragging;
    private bool _suppressNextTabClick;

    internal int TabCountForTest => _tabs.Count;

    internal int ActiveTabIndexForTest => _activeTab is null ? -1 : _tabs.IndexOf(_activeTab);

    internal Task CloseTabForTestAsync() =>
        _activeTab is null ? Task.CompletedTask : CloseTabAsync(_activeTab);

    private DocumentTab? ActiveTab => _activeTab;

    /// <summary>Copies the window's mirror fields back into the tab that is about to lose focus.</summary>
    private void CaptureActiveTab()
    {
        if (_activeTab is null)
        {
            return;
        }

        var tab = _activeTab;
        tab.Path = _path;
        tab.Encoding = _encoding;
        tab.Newline = _newline;
        tab.Dirty = _dirty;
        tab.ReadOnly = _readOnly;
        tab.TooLarge = _tooLarge;
        tab.FileLength = _fileLength;
        tab.LastWriteUtc = _lastWriteUtc;
        tab.Draft = _lastDraft;
        tab.CaretOffset = _editor.CaretOffset;
        tab.ScrollOffset = _editorScrollViewer?.Offset.Y ?? tab.ScrollOffset;
    }

    /// <summary>Points the editor and the mirror fields at <paramref name="tab"/>.</summary>
    private void AdoptTab(DocumentTab tab)
    {
        _activeTab = tab;
        _path = tab.Path;
        _encoding = tab.Encoding;
        _newline = tab.Newline;
        _dirty = tab.Dirty;
        _readOnly = tab.ReadOnly;
        _tooLarge = tab.TooLarge;
        _fileLength = tab.FileLength;
        _lastWriteUtc = tab.LastWriteUtc;
        _lastDraft = tab.Draft;
        _ignoredExternalWrite = default;
        _ignoredExternalLength = -1;

        _suppressEditorEvents = true;
        try
        {
            if (!ReferenceEquals(_editor.Document, tab.Document))
            {
                InvalidateTextSnapshot();
                _editor.Document = tab.Document;
            }

            _editor.Encoding = tab.Encoding.ToEncoding();
            _editor.IsModified = tab.Dirty;
            _editor.IsReadOnly = tab.TooLarge;
        }
        finally
        {
            _suppressEditorEvents = false;
        }

        ApplyWordWrap();
        _editor.CaretOffset = Math.Clamp(tab.CaretOffset, 0, tab.Document.TextLength);
        if (_editorScrollViewer is not null)
        {
            _editorScrollViewer.Offset = new Vector(0, tab.ScrollOffset);
        }

        _previewDirty = true;
        WatchCurrentDocument();
        UpdateChrome();
        UpdateEditorVisibility();
        UpdateTabStrip();
    }

    private DocumentTab AddTab()
    {
        var tab = new DocumentTab();
        _tabs.Add(tab);
        _activeTab = tab;
        return tab;
    }

    /// <summary>
    /// The active tab can take a new file when it is an empty, clean, unsaved buffer; anything
    /// else gets a fresh tab so nothing the user typed is thrown away.
    /// </summary>
    private bool ActiveTabCanBeReused =>
        _activeTab is not null &&
        _activeTab.Path is null &&
        !_activeTab.Dirty &&
        _activeTab.Document.TextLength == 0;

    private async Task ActivateTabAsync(DocumentTab tab)
    {
        if (ReferenceEquals(tab, _activeTab))
        {
            _editor.Focus();
            return;
        }

        CaptureActiveTab();
        AdoptTab(tab);
        await ParseAndRenderAsync(immediate: true);
        _editor.Focus();
    }

    private async Task NewTabAsync()
    {
        CaptureActiveTab();
        var tab = AddTab();
        AdoptTab(tab);
        UpdateTabStrip();
        await ParseAndRenderAsync(immediate: true);
        _editor.Focus();
    }

    private async Task CloseTabAsync(DocumentTab tab)
    {
        if (ReferenceEquals(tab, _activeTab))
        {
            if (!await ConfirmUnsavedAsync())
            {
                return;
            }

            DeleteCurrentDraft();
        }
        else if (tab.Dirty)
        {
            // A background tab with unsaved text keeps its draft; closing it discards the buffer.
            if (tab.Draft is not null)
            {
                _services.Drafts.Delete(tab.Draft);
            }
        }

        var index = _tabs.IndexOf(tab);
        if (index < 0)
        {
            return;
        }

        _tabs.RemoveAt(index);
        if (ReferenceEquals(tab, _activeTab))
        {
            _activeTab = null;
            var next = _tabs.Count == 0 ? AddTab() : _tabs[Math.Min(index, _tabs.Count - 1)];
            AdoptTab(next);
            await ParseAndRenderAsync(immediate: true);
        }

        UpdateTabStrip();
        UpdateChrome();
        _editor.Focus();
    }

    private async Task CloseOtherTabsAsync(DocumentTab keep)
    {
        foreach (var tab in _tabs.Where(tab => !ReferenceEquals(tab, keep)).ToArray())
        {
            await CloseTabAsync(tab);
        }

        await ActivateTabAsync(keep);
    }

    private async Task CycleTabAsync(int delta)
    {
        if (_tabs.Count < 2 || _activeTab is null)
        {
            return;
        }

        var index = _tabs.IndexOf(_activeTab);
        var next = (index + delta) % _tabs.Count;
        if (next < 0)
        {
            next += _tabs.Count;
        }

        await ActivateTabAsync(_tabs[next]);
    }

    private Control BuildTabStrip()
    {
        _tabStrip = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };

        _tabStrip.AddHandler(PointerPressedEvent, OnTabStripPointerPressed, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _tabStrip.AddHandler(PointerMovedEvent, OnTabStripPointerMoved, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _tabStrip.AddHandler(PointerReleasedEvent, OnTabStripPointerReleased, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        var scroller = new ScrollViewer
        {
            Content = _tabStrip,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };

        var host = new Border
        {
            Height = 40,
            Padding = new Thickness(14, 0, 14, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Child = scroller
        };
        host.Classes.Add("tabstrip");
        _tabStripHost = host;
        return host;
    }

    /// <summary>Rebuilds the strip. With a handful of tabs a rebuild is cheaper than diffing.</summary>
    private void UpdateTabStrip()
    {
        var strip = _tabStrip;
        if (strip is null)
        {
            return;
        }

        strip.Children.Clear();
        foreach (var tab in _tabs)
        {
            strip.Children.Add(BuildTabButton(tab));
        }

        strip.Children.Add(BuildNewTabButton());
        UpdateTabOverflow();
    }

    private void UpdateTabOverflow()
    {
        // The strip lives in a horizontal ScrollViewer, so any overflow stays reachable
        // with the wheel or the tab keys. This hook is intentionally kept small.
    }

    private Control BuildTabButton(DocumentTab tab)
    {
        var active = ReferenceEquals(tab, _activeTab);
        var title = tab.Path is null
            ? _services.Localization.T("L.Untitled")
            : Path.GetFileName(tab.Path);

        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
            ColumnSpacing = 5,
            VerticalAlignment = VerticalAlignment.Center
        };

        var icon = CreateIcon("IconDocument", 13, active ? "Coral" : "InkTertiary");
        content.Children.Add(icon);

        var label = new TextBlock
        {
            Text = title,
            FontSize = 12.5,
            MaxWidth = 180,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(label, TextBlock.ForegroundProperty, active ? "Ink" : "InkSecondary");
        Grid.SetColumn(label, 1);
        content.Children.Add(label);

        var dirty = new Border
        {
            Width = 5,
            Height = 5,
            CornerRadius = new CornerRadius(3),
            Background = ThemeResources.Brush("Coral", Color.Parse("#3473F2")),
            IsVisible = tab.Dirty,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(dirty, 2);
        content.Children.Add(dirty);

        var closeLabel = new TextBlock
        {
            Text = "×",
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(closeLabel, TextBlock.ForegroundProperty, "InkTertiary");
        var close = new Button
        {
            Content = closeLabel,
            Width = 18,
            Height = 18,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(5),
            VerticalAlignment = VerticalAlignment.Center
        };
        close.Classes.Add("icon");
        HoverTip.Attach(close, _services.Localization.T("L.CloseTab"));
        close.Click += async (_, e) =>
        {
            e.Handled = true;
            await CloseTabAsync(tab);
        };
        Grid.SetColumn(close, 3);
        content.Children.Add(close);

        var button = new Button
        {
            Content = content,
            Tag = tab,
            Height = 30,
            Padding = new Thickness(9, 0, 6, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(9),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        button.Classes.Add("tabButton");
        if (active)
        {
            button.Classes.Add("active");
        }

        HoverTip.Attach(button, tab.Path ?? title);
        button.Click += async (_, _) =>
        {
            if (_suppressNextTabClick)
            {
                _suppressNextTabClick = false;
                return;
            }

            await ActivateTabAsync(tab);
        };
        return button;
    }

    private Control BuildNewTabButton()
    {
        var button = new Button
        {
            Content = new TextBlock { Text = "+", FontSize = 15, VerticalAlignment = VerticalAlignment.Center },
            Width = 26,
            Height = 26,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"))
        };
        _newTabButton = button;
        HoverTip.Attach(button, _services.Localization.T("L.NewTabPlain"));
        LocalizationService.Bind(
            button,
            Avalonia.Automation.AutomationProperties.NameProperty,
            "L.NewTabPlain");
        button.Click += async (_, _) => await NewTabAsync();
        return button;
    }

    private void OnTabStripPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is not Visual source ||
            FindTabButton(source) is not { Tag: DocumentTab tab } button)
        {
            return;
        }

        var point = e.GetCurrentPoint(button);
        if (point.Properties.IsRightButtonPressed)
        {
            e.Handled = true;
            ShowTabContextMenu(button, tab);
            return;
        }

        if (point.Properties.IsMiddleButtonPressed)
        {
            e.Handled = true;
            _ = CloseTabAsync(tab);
            return;
        }

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        _suppressNextTabClick = false;
        _tabDragTab = tab;
        _tabDragPointer = e.Pointer;
        _tabDragStart = e.GetPosition(_tabStrip);
        _tabDragging = false;
    }

    private void OnTabStripPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_tabDragTab is null || _tabStrip is null)
        {
            return;
        }

        if (!e.GetCurrentPoint(_tabStrip).Properties.IsLeftButtonPressed)
        {
            ResetTabDrag();
            return;
        }

        var position = e.GetPosition(_tabStrip);
        if (!_tabDragging)
        {
            if (Math.Abs(position.X - _tabDragStart.X) < 6)
            {
                return;
            }

            _tabDragging = true;
            e.Pointer.Capture(_tabStrip);
        }

        e.Handled = true;
        var from = _tabs.IndexOf(_tabDragTab);
        if (from < 0)
        {
            return;
        }

        var target = from;
        for (var i = 0; i < _tabStrip.Children.Count; i++)
        {
            if (_tabStrip.Children[i] is not Button { Tag: DocumentTab } candidate ||
                ReferenceEquals(candidate, _tabDragTab))
            {
                continue;
            }

            var bounds = candidate.Bounds;
            if (bounds.Width <= 0)
            {
                continue;
            }

            var center = bounds.X + bounds.Width / 2;
            if (i < from && position.X < center)
            {
                target = Math.Min(target, i);
            }
            else if (i > from && position.X > center)
            {
                target = Math.Max(target, i);
            }
        }

        if (target != from)
        {
            _tabs.RemoveAt(from);
            _tabs.Insert(target, _tabDragTab);
            UpdateTabStrip();
        }
    }

    private void OnTabStripPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_tabDragTab is null || !_tabDragging)
        {
            ResetTabDrag();
            return;
        }

        e.Handled = true;
        _suppressNextTabClick = true;
        ResetTabDrag();
    }

    private void ResetTabDrag()
    {
        if (_tabDragging && _tabDragPointer is not null)
        {
            _tabDragPointer.Capture(null);
        }

        _tabDragging = false;
        _tabDragTab = null;
        _tabDragPointer = null;
    }

    private Button? FindTabButton(Visual source)
    {
        if (source is Button { Tag: DocumentTab } direct)
        {
            return direct;
        }

        return source.GetVisualAncestors().OfType<Button>()
            .FirstOrDefault(candidate => candidate.Tag is DocumentTab);
    }

    private void ShowTabContextMenu(Button button, DocumentTab tab)
    {
        var loc = _services.Localization;
        ShowMenu(button, new List<MenuEntry>
        {
            new(loc.T("L.CloseTab"), () => _ = CloseTabAsync(tab), ShortcutHintOrNull("closeTab")),
            new(loc.T("L.CloseOthers"), () => _ = CloseOtherTabsAsync(tab))
        });
    }
}
