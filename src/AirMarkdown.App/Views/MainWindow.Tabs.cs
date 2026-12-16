using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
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
    }

    private readonly List<DocumentTab> _tabs = [];
    private DocumentTab? _activeTab;
    private StackPanel? _tabStrip;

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

        var scroller = new ScrollViewer
        {
            Content = _tabStrip,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        };

        var host = new Border
        {
            Height = 34,
            Padding = new Thickness(10, 0, 10, 0),
            Background = ThemeResources.Brush("SurfaceAlt", Color.Parse("#F6F2EB")),
            BorderBrush = ThemeResources.Brush("Border", Color.Parse("#E0D9CD")),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = scroller
        };
        host.Classes.Add("tabstrip");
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
    }

    private Control BuildTabButton(DocumentTab tab)
    {
        var active = ReferenceEquals(tab, _activeTab);
        var title = tab.Path is null
            ? _services.Localization.T("L.Untitled")
            : Path.GetFileName(tab.Path);

        var label = new TextBlock
        {
            Text = tab.Dirty ? "• " + title : title,
            FontSize = 12.5,
            MaxWidth = 180,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ThemeResources.Brush(
                active ? "Ink" : "InkSecondary",
                Color.Parse(active ? "#1D232C" : "#69645C"))
        };

        var close = new Button
        {
            Content = "×",
            FontSize = 13,
            Width = 18,
            Height = 18,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0)
        };
        HoverTip.Attach(close, _services.Localization.T("L.Close"));
        close.Click += async (_, e) =>
        {
            e.Handled = true;
            await CloseTabAsync(tab);
        };

        var content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        content.Children.Add(label);
        content.Children.Add(close);

        var button = new Button
        {
            Content = content,
            Height = 26,
            Padding = new Thickness(10, 0, 6, 0),
            Background = ThemeResources.Brush(
                active ? "Surface" : "SurfaceAlt",
                Color.Parse(active ? "#FBFAF7" : "#F6F2EB")),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7)
        };
        HoverTip.Attach(button, tab.Path ?? title);
        button.Click += async (_, _) => await ActivateTabAsync(tab);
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
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C"))
        };
        HoverTip.Attach(button, _services.Localization.T("L.NewTab"));
        button.Click += async (_, _) => await NewTabAsync();
        return button;
    }
}
