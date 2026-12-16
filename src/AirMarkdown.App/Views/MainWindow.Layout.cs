using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.VisualTree;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AirMarkdown.App.Editing;
using AirMarkdown.App.Preview;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;
using AvaloniaShape = Avalonia.Controls.Shapes.Shape;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private Border _titleBar = null!;
    private Border _sidebar = null!;
    private Border _statusBar = null!;
    private Grid _bodyGrid = null!;
    private Border _editorHost = null!;
    private Border _previewHost = null!;
    private Grid _contentGrid = null!;
    private Border _splitHandle = null!;
    private Border _splitLine = null!;
    private TextBlock _fileNameText = null!;
    private Border _dirtyDot = null!;
    private StackPanel _titleCenter = null!;
    private TextBlock _folderNameText = null!;
    private Border _dropOverlay = null!;
    private TextBlock _dropText = null!;
    private Canvas _tipLayer = null!;
    private Border _tipBubble = null!;
    private TextBlock _tipText = null!;
    private bool _updatingTableOfContents;
    private Border _formatBar = null!;
    private TextBlock _emptyHint = null!;
    private TextBlock _emptyShortcut = null!;
    private TextBlock _statusText = null!;
    private TextBlock _pathText = null!;
    private TextBlock _lineColText = null!;
    private TextBlock _wordsText = null!;
    private TextBlock _charsText = null!;
    private TextBlock _encodingText = null!;
    private TextBlock _newlineText = null!;
    private TextBlock _viewText = null!;
    private Border _statusDot = null!;
    private Button _languageButton = null!;
    private Button _themeButton = null!;
    private Button _exportButton = null!;
    private Button _settingsButton = null!;
    private Button _aboutButton = null!;
    private Button _githubButton = null!;
    private Button _maxButton = null!;
    private Button _recentButton = null!;
    private AvaloniaPath _recentChevron = null!;

    internal Button RecentButtonForTest => _recentButton;
    private AvaloniaPath _maxIcon = null!;
    private Button _editToggle = null!;
    private Button _splitToggle = null!;
    private Button _previewToggle = null!;
    private Button _filesTab = null!;
    private Button _outlineTab = null!;    private ListBox _fileList = null!;
    private ListBox _outlineList = null!;
    private Border _fileListHost = null!;
    private Border _outlineHost = null!;
    private Border _emptyState = null!;
    private Border _previewEmpty = null!;
    private TextBlock _previewEmptyText = null!;
    private TextEditor _editor = null!;
    private ListBox _previewList = null!;    private Canvas _preeditCanvas = null!;
    private TextBlock _preeditText = null!;
    private PreeditController _preedit = null!;
    private PreviewContext _previewContext = null!;
    private bool _splitDragging;

    private void BuildUi()
    {
        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("44,Auto,Auto,*,28")
        };

        _titleBar = BuildTitleBar();
        root.Children.Add(_titleBar);

        var tabStrip = BuildTabStrip();
        Grid.SetRow(tabStrip, 1);
        root.Children.Add(tabStrip);

        _formatBar = BuildFormatBar();
        Grid.SetRow(_formatBar, 2);
        root.Children.Add(_formatBar);

        var body = new Grid { ColumnDefinitions = new ColumnDefinitions("240,*") };
        _bodyGrid = body;
        _sidebar = BuildSidebar();
        body.Children.Add(_sidebar);

        var content = BuildContent();
        Grid.SetColumn(content, 1);
        body.Children.Add(content);

        Grid.SetRow(body, 3);
        root.Children.Add(body);

        _statusBar = BuildStatusBar();
        Grid.SetRow(_statusBar, 4);
        root.Children.Add(_statusBar);

        _dropOverlay = new Border
        {
            BorderBrush = ThemeResources.Brush("BorderStrong", Color.Parse("#C7BEB0")),
            BorderThickness = new Thickness(2),
            Background = new SolidColorBrush(Color.FromArgb(0x14, 0xE3, 0x56, 0x3B)),
            IsVisible = false,
            IsHitTestVisible = false,
            ZIndex = 50,
            Child = _dropText = new TextBlock
            {
                Text = "松开以打开",
                FontSize = 18,
                FontWeight = FontWeight.SemiBold,
                Foreground = ThemeResources.Brush("Ink", Color.Parse("#1D232C")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        LocalizationService.BindText(_dropText, "L.DropHint");
        root.Children.Add(_dropOverlay);

        // Hover hints are drawn here instead of using Avalonia ToolTip: opening a ToolTip
        // Popup throws InvalidCastException under NativeAOT.
        _tipLayer = new Canvas { IsHitTestVisible = false, ZIndex = 100 };
        Grid.SetRowSpan(_tipLayer, 5);
        _tipText = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.NoWrap };
        ThemeResources.SetDynamic(_tipText, TextBlock.ForegroundProperty, "Ink");
        _tipBubble = new Border
        {
            Child = _tipText,
            IsVisible = false,
            IsHitTestVisible = false,
            Padding = new Thickness(8, 4),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            MaxWidth = 460
        };
        ThemeResources.SetDynamic(_tipBubble, Border.BackgroundProperty, "SurfaceAlt");
        ThemeResources.SetDynamic(_tipBubble, Border.BorderBrushProperty, "Border");
        _tipLayer.Children.Add(_tipBubble);
        root.Children.Add(_tipLayer);
        HoverTip.Initialize(_tipLayer, _tipBubble, _tipText);
        root.AddHandler(PointerPressedEvent, (_, _) => HoverTip.Hide(), RoutingStrategies.Tunnel);

        Content = root;
    }

    private Border BuildFormatBar()
    {
        var bar = new Border
        {
            Height = 36,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Background = Brushes.Transparent,
            Padding = new Thickness(10, 0)
        };
        ThemeResources.SetDynamic(bar, Border.BorderBrushProperty, "Border");

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center
        };
        panel.Children.Add(FormatButton("B", "L.FormatBold", () => WrapSelection("**", "**"), bold: true));
        panel.Children.Add(FormatButton("I", "L.FormatItalic", () => WrapSelection("*", "*"), italic: true));
        panel.Children.Add(FormatButton("S", "L.FormatStrikethrough", () => WrapSelection("~~", "~~")));
        panel.Children.Add(FormatButton("</>", "L.FormatCode", () => WrapSelection("`", "`")));
        panel.Children.Add(FormatButton("A", "L.FormatLink", InsertLink));
        panel.Children.Add(Separator());
        panel.Children.Add(FormatButton("H1", "L.FormatHeading1", () => ApplyHeading(1)));
        panel.Children.Add(FormatButton("H2", "L.FormatHeading2", () => ApplyHeading(2)));
        panel.Children.Add(Separator());
        panel.Children.Add(FormatButton("*", "L.FormatBulletList", () => ToggleLinePrefix("- ")));
        panel.Children.Add(FormatButton("1.", "L.FormatOrderedList", ToggleOrderedList));
        panel.Children.Add(FormatButton(">", "L.FormatQuote", () => ToggleLinePrefix("> ")));
        panel.Children.Add(FormatButton("[ ]", "L.FormatTask", ToggleTaskList));
        panel.Children.Add(Separator());
        panel.Children.Add(FormatButton("TBL", "L.FormatTable", InsertTable));
        panel.Children.Add(FormatButton("IMG", "L.FormatImage", () => _ = PickAndInsertImageAsync()));
        panel.Children.Add(FormatButton("-", "L.FormatRule", InsertHorizontalRule));

        bar.Child = panel;
        return bar;
    }

    private Button FormatButton(string label, string tooltipKey, Action action, bool bold = false, bool italic = false)
    {
        var button = new Button
        {
            Content = new TextBlock
            {
                Text = label,
                FontSize = 13,
                FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
                FontStyle = italic ? FontStyle.Italic : FontStyle.Normal
            },
            Width = label.Length > 1 ? 36 : 28,
            Height = 26,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Classes.Add("formatButton");
        HoverTip.Bind(button, tooltipKey);
        button.Click += (_, _) =>
        {
            action();
            _editor.Focus();
        };
        return button;
    }

    private static Border Separator() => new()
    {
        Width = 1,
        Height = 16,
        Margin = new Thickness(4, 0),
        Opacity = 0.6,
        Background = ThemeResources.Brush("Border", Color.Parse("#E0D9CD"))
    };

    private Border BuildTitleBar()
    {
        var bar = new Border { Height = 44 };
        bar.Classes.Add("titlebar");
        bar.PointerPressed += OnTitleBarPointerPressed;

        var grid = new Grid();

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 9,
            Margin = new Thickness(16, 0, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center
        };
        var mark = new Border
        {
            Width = 24,
            Height = 24,
            CornerRadius = new CornerRadius(7),
            ClipToBounds = true,
            Child = new Image
            {
                Source = new Bitmap(AssetLoader.Open(new Uri("avares://AirMarkdown/Assets/airmarkdown.png"))),
                Stretch = Stretch.Uniform,
                Width = 24,
                Height = 24
            }
        };
        left.Children.Add(mark);
        var brand = Text("L.AppName");
        brand.Classes.Add("brand");
        left.Children.Add(brand);
        grid.Children.Add(left);

        var center = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleCenter = center;
        _fileNameText = new TextBlock
        {
            MaxWidth = 380,
            FontSize = 14,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        _fileNameText.Classes.Add("title");
        _dirtyDot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(3),
            Background = ThemeResources.Brush("Caution", Color.Parse("#B26B1F")),
            IsVisible = false,
            VerticalAlignment = VerticalAlignment.Center
        };
        center.Children.Add(_fileNameText);
        center.Children.Add(_dirtyDot);
        grid.Children.Add(center);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        _editToggle = CreateViewToggle("IconEdit", "L.Edit", () => SetViewMode(ViewEdit));
        _splitToggle = CreateViewToggle("IconSplit", "L.Split", () => SetViewMode(ViewSplit));
        _previewToggle = CreateViewToggle("IconPreview", "L.Preview", () => SetViewMode(ViewPreview));

        var viewGroup = new Border
        {
            Background = ThemeResources.Brush("SurfaceAlt", Color.Parse("#F6F2EB")),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(2),
            Margin = new Thickness(0, 0, 4, 0)
        };
        ThemeResources.SetDynamic(viewGroup, Border.BackgroundProperty, "SurfaceAlt");
        var viewStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        viewStack.Children.Add(_editToggle);
        viewStack.Children.Add(_splitToggle);
        viewStack.Children.Add(_previewToggle);
        viewGroup.Child = viewStack;
        right.Children.Add(viewGroup);

        _exportButton = CreateIconButton("IconExport", "L.ExportHtml", () => _ = ExportHtmlAsync(), size: 17);
        _themeButton = CreateIconButton("IconMoon", "L.Theme", ToggleTheme, size: 17);
        _settingsButton = CreateIconButton("IconSettings", "L.Settings", () => _ = SettingsWindow.ShowAsync(this, _services), size: 17);
        _aboutButton = CreateIconButton("IconInfo", "L.About", () => _ = AboutWindow.ShowAsync(this, _services), size: 17);

        _languageButton = new Button
        {
            Content = "中",
            Height = 30,
            MinWidth = 34,
            Padding = new Thickness(8, 0),
            Margin = new Thickness(2, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        HoverTip.Bind(_languageButton, "L.SwitchLanguage");
        LocalizationService.Bind(_languageButton, AutomationProperties.NameProperty, "L.SwitchLanguage");
        _languageButton.Click += (_, _) => ToggleLanguage();

        right.Children.Add(_exportButton);
        right.Children.Add(_themeButton);
        right.Children.Add(_languageButton);
        right.Children.Add(_settingsButton);
        right.Children.Add(_aboutButton);

        if (OperatingSystem.IsWindows())
        {
            right.Children.Add(new Border
            {
                Width = 1,
                Height = 18,
                Margin = new Thickness(6, 0),
                Background = ThemeResources.Brush("Border", Color.Parse("#E0D9CD"))
            });
            var minimize = CreateWindowButton("IconMinimize", "L.Minimize", () => WindowState = WindowState.Minimized);
            var minimizeLine = new Border
            {
                Width = 14,
                Height = 1.5,
                CornerRadius = new CornerRadius(0.75),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ThemeResources.SetDynamic(minimizeLine, Border.BackgroundProperty, "InkSecondary");
            minimize.Content = minimizeLine;
            _maxIcon = CreateIcon("IconMaximize", 14, "InkSecondary");
            _maxButton = CreateWindowButton("IconMaximize", "L.Maximize", ToggleMaximize);
            _maxButton.Content = _maxIcon;
            var close = CreateWindowButton("IconClose", "L.Close", Close);
            close.Classes.Add("close");
            right.Children.Add(minimize);
            right.Children.Add(_maxButton);
            right.Children.Add(close);
        }

        grid.Children.Add(right);
        bar.Child = grid;
        return bar;
    }

    private Border BuildSidebar()
    {
        var sidebar = new Border { Width = 240 };
        sidebar.Classes.Add("sidebar");

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        var header = new StackPanel { Spacing = 0, Margin = new Thickness(0) };

        var titleRow = new Grid
        {
            Height = 40,
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(16, 0, 10, 0)
        };
        var label = Text("L.Files", "sectionLabel");
        label.VerticalAlignment = VerticalAlignment.Center;
        titleRow.Children.Add(label);

        var headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            VerticalAlignment = VerticalAlignment.Center
        };
        var openFile = CreateIconButton("IconFilePlus", "L.OpenFile", () => _ = PickAndOpenFileAsync(), size: 16);
        openFile.Content = CreateSidebarIcon("IconFilePlus", 16);
        openFile.Width = 28;
        openFile.Height = 28;
        openFile.VerticalAlignment = VerticalAlignment.Center;
        headerActions.Children.Add(openFile);

        var openFolder = CreateIconButton("IconFolderOpen", "L.OpenFolder", () => _ = PickAndOpenFolderAsync(), size: 16);
        openFolder.Content = CreateSidebarIcon("IconFolderOpen", 16);
        openFolder.Width = 28;
        openFolder.Height = 28;
        openFolder.VerticalAlignment = VerticalAlignment.Center;
        headerActions.Children.Add(openFolder);

        var refresh = CreateIconButton("IconRefresh", "L.Refresh", () => _ = RefreshFolderAsync(), size: 16);
        refresh.Content = CreateSidebarIcon("IconRefresh", 16);
        refresh.Width = 28;
        refresh.Height = 28;
        refresh.VerticalAlignment = VerticalAlignment.Center;
        headerActions.Children.Add(refresh);

        var newFile = CreateIconButton("IconPlus", "L.NewFile", () => _ = NewFileAsync(), size: 16);
        newFile.Content = CreateSidebarIcon("IconPlus", 16);
        newFile.Width = 28;
        newFile.Height = 28;
        newFile.VerticalAlignment = VerticalAlignment.Center;
        headerActions.Children.Add(newFile);

        var rename = CreateIconButton("IconEdit", "L.RenameFile", () => _ = RenameSelectedFileAsync(), size: 16);
        rename.Content = CreateSidebarIcon("IconEdit", 16);
        rename.Width = 28;
        rename.Height = 28;
        rename.VerticalAlignment = VerticalAlignment.Center;
        headerActions.Children.Add(rename);

        var remove = CreateIconButton("IconClose", "L.DeleteFile", () => _ = DeleteSelectedFileAsync(), size: 16);
        remove.Content = CreateSidebarIcon("IconClose", 16);
        remove.Width = 28;
        remove.Height = 28;
        remove.VerticalAlignment = VerticalAlignment.Center;
        headerActions.Children.Add(remove);

        Grid.SetColumn(headerActions, 1);
        titleRow.Children.Add(headerActions);

        header.Children.Add(titleRow);

        _folderNameText = new TextBlock
        {
            FontSize = 13,
            Height = 30,
            Margin = new Thickness(16, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        header.Children.Add(_folderNameText);

        var tabs = new Border
        {
            Background = ThemeResources.Brush("SurfaceAlt", Color.Parse("#F6F2EB")),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(2),
            Margin = new Thickness(12, 9, 12, 7)
        };
        ThemeResources.SetDynamic(tabs, Border.BackgroundProperty, "SurfaceAlt");
        var tabStack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        _filesTab = new Button { Content = Text("L.Files"), Height = 26, Padding = new Thickness(10, 0) };
        _filesTab.Classes.Add("viewSegment");
        _filesTab.Click += (_, _) => SetSidebarMode(0);
        _outlineTab = new Button { Content = Text("L.OutlineTab"), Height = 26, Padding = new Thickness(10, 0) };
        _outlineTab.Classes.Add("viewSegment");
        _outlineTab.Click += (_, _) => SetSidebarMode(1);
        tabStack.Children.Add(_filesTab);
        tabStack.Children.Add(_outlineTab);
        tabs.Child = tabStack;
        header.Children.Add(tabs);
        grid.Children.Add(header);

        _fileList = new ListBox
        {
            ItemsSource = _folderEntries,
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new FuncDataTemplate<FolderEntry>(
                (entry, _) => BuildFolderRow(entry),
                supportsRecycling: true)
        };
        _fileList.Classes.Add("sidebar");
        _fileList.SelectionChanged += OnFileSelectionChanged;
        _fileList.KeyDown += OnFileListKeyDown;

        var emptyFiles = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            Margin = new Thickness(14, 8, 14, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        LocalizationService.BindText(emptyFiles, "L.FolderEmpty");

        _fileListHost = new Border { Child = _fileList };
        var filesGrid = new Grid();
        filesGrid.Children.Add(_fileListHost);
        filesGrid.Children.Add(emptyFiles);
        _fileListHost.Tag = emptyFiles;

        _outlineList = new ListBox
        {
            ItemsSource = _outline,
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new FuncDataTemplate<OutlineItem>(
                (item, _) => BuildOutlineRow(item),
                supportsRecycling: true)
        };
        _outlineList.Classes.Add("sidebar");
        _outlineList.SelectionChanged += OnOutlineSelectionChanged;
        var emptyOutline = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            Margin = new Thickness(14, 8, 14, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        LocalizationService.BindText(emptyOutline, "L.NoOutline");
        _outlineHost = new Border { Child = _outlineList, IsVisible = false };
        var outlineGrid = new Grid();
        outlineGrid.Children.Add(_outlineHost);
        outlineGrid.Children.Add(emptyOutline);
        _outlineHost.Tag = emptyOutline;

        var listHost = new Grid();
        listHost.Children.Add(filesGrid);
        listHost.Children.Add(outlineGrid);
        Grid.SetRow(listHost, 1);
        grid.Children.Add(listHost);

        var footer = new Border
        {
            BorderBrush = ThemeResources.Brush("Border", Color.Parse("#E0D9CD")),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(8, 6)
        };
        _recentButton = new Button
        {
            Height = 34,
            Padding = new Thickness(6, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(8)
        };
        var recentRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var clock = CreateIcon("IconHistory", 16, "InkSecondary");
        clock.Margin = new Thickness(0, 0, 9, 0);
        clock.VerticalAlignment = VerticalAlignment.Center;
        recentRow.Children.Add(clock);
        var recentLabel = Text("L.RecentFiles");
        recentLabel.FontSize = 12.5;
        recentLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(recentLabel, 1);
        recentRow.Children.Add(recentLabel);
        var chevron = CreateIcon("IconChevronRight", 13, "InkSecondary");
        _recentChevron = chevron;
        chevron.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(chevron, 2);
        recentRow.Children.Add(chevron);
        _recentButton.Content = recentRow;
        _recentButton.Click += (_, _) => ShowRecentFlyout();
        footer.Child = _recentButton;
        Grid.SetRow(footer, 2);
        grid.Children.Add(footer);

        sidebar.Child = grid;
        return sidebar;
    }

    private Control BuildFolderRow(FolderEntry entry)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center
        };
        var icon = CreateIcon(entry.IsDirectory ? "IconFolder" : "IconDocument", 15,
            entry.IsDirectory ? "InkTertiary" : "InkSecondary");
        row.Children.Add(icon);
        row.Children.Add(new TextBlock
        {
            Text = entry.Name,
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        return row;
    }

    private Control BuildOutlineRow(OutlineItem item)
    {
        return new TextBlock
        {
            Text = item.Text,
            FontSize = 13,
            Margin = new Thickness((Math.Clamp(item.Level, 1, 6) - 1) * 12, 0, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private Control BuildContent()
    {
        _contentGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1*,8,1*"),
            Margin = new Thickness(0)
        };

        _editor = BuildEditor();

        var editorGrid = new Grid();
        editorGrid.Children.Add(_editor);

        _emptyState = BuildEmptyState();
        editorGrid.Children.Add(_emptyState);

        _preeditCanvas = new Canvas
        {
            IsHitTestVisible = false,
            ClipToBounds = true
        };
        _preeditText = new TextBlock
        {
            IsVisible = false,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = _services.Settings.EditorFontSize,
            Foreground = ThemeResources.Brush("Ink", Color.Parse("#1D232C")),
            Background = ThemeResources.Brush("EditorBackground", Color.Parse("#EAE5DC")),
            TextDecorations = Avalonia.Media.TextDecorations.Underline
        };
        _preeditCanvas.Children.Add(_preeditText);
        editorGrid.Children.Add(_preeditCanvas);

        _editorHost = new Border
        {
            Child = editorGrid,
            Background = ThemeResources.Brush("EditorBackground", Color.Parse("#EAE5DC")),
            BorderBrush = ThemeResources.Brush("Border", Color.Parse("#E0D9CD")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Margin = new Thickness(10, 10, 5, 10)
        };
        _editorHost.Classes.Add("editorHost");
        _contentGrid.Children.Add(_editorHost);

        _splitHandle = new Border
        {
            Width = 8,
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.SizeWestEast)
        };
        _splitLine = new Border
        {
            Width = 1,
            Background = ThemeResources.Brush("Border", Color.Parse("#E0D9CD")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        _splitHandle.Child = _splitLine;
        _splitHandle.PointerPressed += OnSplitPointerPressed;
        _splitHandle.PointerMoved += OnSplitPointerMoved;
        _splitHandle.PointerReleased += OnSplitPointerReleased;
        _splitHandle.DoubleTapped += (_, _) => SetSplitRatio(0.5);
        _splitHandle.PointerEntered += (_, _) =>
            _splitLine.Background = ThemeResources.Brush("BorderStrong", Color.Parse("#C7BEB0"));
        _splitHandle.PointerExited += (_, _) =>
            _splitLine.Background = ThemeResources.Brush("Border", Color.Parse("#E0D9CD"));
        Grid.SetColumn(_splitHandle, 1);
        _contentGrid.Children.Add(_splitHandle);

        var previewGrid = new Grid();
        _previewContext = CreatePreviewContext();
        _previewList = new ListBox
        {
            ItemsSource = _blocks,
            Padding = new Thickness(48, 32, 48, 64),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            ItemTemplate = new FuncDataTemplate<MarkdownBlock>(
                (block, _) => block is null ? new Border() : new PreviewBlockView(block, _previewContext),
                supportsRecycling: false),
            SelectionMode = SelectionMode.Single
        };
        _previewList.Classes.Add("preview");
        _previewList.AddHandler(PointerWheelChangedEvent, OnPreviewPointerWheel, RoutingStrategies.Tunnel);
        previewGrid.Children.Add(_previewList);

        _previewEmpty = BuildPreviewEmpty();
        previewGrid.Children.Add(_previewEmpty);

        _previewHost = new Border
        {
            Child = previewGrid,
            Background = ThemeResources.Brush("PreviewBackground", Color.Parse("#EAE5DC")),
            BorderBrush = ThemeResources.Brush("Border", Color.Parse("#E0D9CD")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            ClipToBounds = true,
            Margin = new Thickness(5, 10, 10, 10)
        };
        _previewHost.Classes.Add("previewHost");
        Grid.SetColumn(_previewHost, 2);
        _contentGrid.Children.Add(_previewHost);

        return _contentGrid;
    }

    private TextEditor BuildEditor()
    {
        var editor = new TextEditor
        {
            Document = new TextDocument(),
            ShowLineNumbers = _services.Settings.ShowLineNumbers,
            WordWrap = _services.Settings.WordWrap,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = _services.Settings.EditorFontSize,
            Foreground = ThemeResources.Brush("Ink", Color.Parse("#1D232C")),
            Background = Brushes.Transparent,
            Padding = new Thickness(22, 14, 22, 48),
            HorizontalScrollBarVisibility = _services.Settings.WordWrap
                ? ScrollBarVisibility.Disabled
                : ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };

        editor.Options.ConvertTabsToSpaces = true;
        editor.Options.IndentationSize = 4;
        editor.Options.AcceptsTab = true;
        editor.Options.EnableImeSupport = true;
        editor.Options.EnableHyperlinks = false;
        editor.Options.EnableEmailHyperlinks = false;
        editor.Options.AllowScrollBelowDocument = true;
        editor.Options.ShowBoxForControlCharacters = false;
        editor.Options.LineHeightFactor = 1.55;

        editor.TextArea.CaretBrush = ThemeResources.Brush("Ink", Color.Parse("#1D232C"));
        editor.TextArea.SelectionBrush = ThemeResources.Brush("Selection", Color.FromArgb(0x44, 0xE3, 0x56, 0x3B));
        editor.TextArea.SelectionForeground = null;
        editor.TextArea.SelectionCornerRadius = 2;

        MarkdownHighlighting.Apply(editor, _services.Theme.IsDark);

        _preedit = new PreeditController(editor.TextArea, OnPreeditChanged);
        _preedit.Attach();
        return editor;
    }

    private Border BuildEmptyState()
    {
        var stack = new StackPanel
        {
            Spacing = 0,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 420
        };

        var icon = CreateIcon("IconDocument", 36, "InkTertiary");
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        stack.Children.Add(icon);

        var title = Text("L.EmptyTitle");
        title.FontSize = 20;
        title.FontWeight = FontWeight.SemiBold;
        title.TextWrapping = TextWrapping.Wrap;
        title.TextAlignment = TextAlignment.Center;
        title.Margin = new Thickness(0, 16, 0, 0);
        stack.Children.Add(title);

        var hint = Text("L.EmptyHint");
        _emptyHint = hint;
        hint.FontSize = 14;
        hint.Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C"));
        hint.TextWrapping = TextWrapping.Wrap;
        hint.TextAlignment = TextAlignment.Center;
        hint.Margin = new Thickness(0, 8, 0, 0);
        stack.Children.Add(hint);

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 22, 0, 0)
        };
        var openFile = new Button { Content = Text("L.OpenFile"), MinWidth = 116 };
        openFile.Classes.Add("primary");
        openFile.Click += (_, _) => _ = PickAndOpenFileAsync();
        var openFolder = new Button { Content = Text("L.OpenFolder"), MinWidth = 116, Height = 42 };
        openFolder.Classes.Add("ghost");
        openFolder.Click += (_, _) => _ = PickAndOpenFolderAsync();
        actions.Children.Add(openFile);
        actions.Children.Add(openFolder);
        stack.Children.Add(actions);

        var shortcuts = new TextBlock
        {
            Text = "Ctrl+O  ·  Ctrl+Shift+O",
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 22, 0, 0)
        };
        _emptyShortcut = shortcuts;
        stack.Children.Add(shortcuts);

        return new Border
        {
            Background = ThemeResources.Brush("EditorBackground", Color.Parse("#EAE5DC")),
            Child = stack
        };
    }

    private Border BuildPreviewEmpty()
    {
        _previewEmptyText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            FontSize = 13,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 280
        };
        LocalizationService.BindText(_previewEmptyText, "L.NoDocument");

        return new Border
        {
            Background = Brushes.Transparent,
            IsHitTestVisible = false,
            Child = _previewEmptyText
        };
    }

    private Border BuildStatusBar()
    {
        var bar = new Border { Height = 28 };
        bar.Classes.Add("statusbar");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(12, 0)
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusDot = new Border
        {
            Width = 7,
            Height = 7,
            CornerRadius = new CornerRadius(4),
            Background = ThemeResources.Brush("Teal", Color.Parse("#2E6F63")),
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusText = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            VerticalAlignment = VerticalAlignment.Center
        };
        _pathText = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 460,
            VerticalAlignment = VerticalAlignment.Center
        };
        left.Children.Add(_statusDot);
        left.Children.Add(_statusText);
        left.Children.Add(_pathText);
        grid.Children.Add(left);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 14,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        _lineColText = StatusText();
        _wordsText = StatusText();
        _charsText = StatusText();
        _encodingText = StatusText();
        _newlineText = StatusText();
        _viewText = StatusText();

        right.Children.Add(_lineColText);
        right.Children.Add(_wordsText);
        right.Children.Add(_charsText);
        right.Children.Add(_encodingText);
        right.Children.Add(_newlineText);
        right.Children.Add(_viewText);

        var github = new Button
        {
            Content = "GitHub",
            FontSize = 12,
            Padding = new Thickness(2, 0),
            Height = 20,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        github.Click += (_, _) => AppServices.OpenExternalUrl("https://github.com/RyzenWang/AirMarkdown");
        _githubButton = github;
        right.Children.Add(github);

        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        bar.Child = grid;
        return bar;
    }

    private static TextBlock StatusText() => new()
    {
        FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
        FontSize = 12,
        Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
        VerticalAlignment = VerticalAlignment.Center
    };

    private Button CreateViewToggle(string iconKey, string tooltipKey, Action onClick)
    {
        var button = new Button
        {
            Content = CreateIcon(iconKey, 16),
            Width = 30,
            Height = 30,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Classes.Add("viewSegment");
        HoverTip.Bind(button, tooltipKey);
        LocalizationService.Bind(button, AutomationProperties.NameProperty, tooltipKey);
        button.Click += (_, _) => onClick();
        return button;
    }

    private Button CreateIconButton(string iconKey, string tooltipKey, Action onClick, double size = 16)
    {
        var button = new Button
        {
            Content = CreateIcon(iconKey, size, "InkSecondary"),
            Classes = { "icon" }
        };
        HoverTip.Bind(button, tooltipKey);
        LocalizationService.Bind(button, AutomationProperties.NameProperty, tooltipKey);
        button.Click += (_, _) => onClick();
        return button;
    }

    private Button CreateWindowButton(string iconKey, string tooltipKey, Action onClick)
    {
        var button = new Button
        {
            Content = CreateIcon(iconKey, 14, "InkSecondary"),
            Classes = { "windowButton" }
        };
        HoverTip.Bind(button, tooltipKey);
        LocalizationService.Bind(button, AutomationProperties.NameProperty, tooltipKey);
        button.Click += (_, _) => onClick();
        return button;
    }

    private static AvaloniaPath CreateIcon(string geometryKey, double size, string brushKey = "Ink")
    {
        var path = new AvaloniaPath
        {
            Data = ThemeResources.Geometry(geometryKey),
            StrokeThickness = 1.6,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = size,
            Height = size,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(path, AvaloniaShape.StrokeProperty, brushKey);
        return path;
    }

    private static Control CreateSidebarIcon(string geometryKey, double size)
    {
        var path = new AvaloniaPath
        {
            Data = ThemeResources.Geometry(geometryKey),
            StrokeThickness = 2.4,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.None,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        ThemeResources.SetDynamic(path, AvaloniaShape.StrokeProperty, "InkSecondary");
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        return new Viewbox
        {
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            Child = canvas,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private static TextBlock Text(string key, string? classes = null)
    {
        var text = new TextBlock();
        LocalizationService.BindText(text, key);
        if (classes is not null)
        {
            foreach (var name in classes.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                text.Classes.Add(name);
            }
        }

        return text;
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.Source is Visual source &&
            (source is Button or ToggleButton ||
             source.GetVisualAncestors().Any(ancestor => ancestor is Button or ToggleButton)))
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        if (e.ClickCount == 1)
        {
            BeginMoveDrag(e);
        }
    }

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void UpdateMaximizeIcon()
    {
        if (_maxIcon is null)
        {
            return;
        }

        var key = WindowState == WindowState.Maximized ? "IconRestore" : "IconMaximize";
        _maxIcon.Data = ThemeResources.Geometry(key);
        _maxButton.Content = _maxIcon;
        HoverTip.SetText(
            _maxButton,
            _services.Localization.T(WindowState == WindowState.Maximized ? "L.RestoreWindow" : "L.Maximize"));
    }

    private void SetSidebarMode(int mode)
    {
        _sidebarMode = mode;
        _fileListHost.IsVisible = mode == 0;
        _outlineHost.IsVisible = mode == 1;
        _recentButton.IsVisible = mode == 0;
        UpdateSegmentStates();
        UpdateOutlineVisibility();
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
        var secondary = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C"));
        button.Foreground = active ? onCoral : secondary;
        if (button.Content is AvaloniaPath path)
        {
            path.Stroke = active ? onCoral : secondary;
        }
    }

    private static void ApplySegment(Button button, bool active)
    {
        var ink = ThemeResources.Brush("Ink", Color.Parse("#1D232C"));
        var secondary = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C"));
        button.Background = active
            ? ThemeResources.Brush("Surface", Color.Parse("#FBFAF7"))
            : Brushes.Transparent;
        button.Foreground = active ? ink : secondary;

        switch (button.Content)
        {
            case AvaloniaPath path:
                path.Stroke = active ? ink : secondary;
                break;
            case TextBlock text:
                text.Foreground = active ? ink : secondary;
                break;
        }
    }

    private void UpdateOutlineVisibility()
    {
        if (_fileListHost.Tag is TextBlock filesEmpty)
        {
            filesEmpty.Text = _services.Localization.T("L.FolderEmpty");
            filesEmpty.IsVisible = _fileListHost.IsVisible && _folder is not null && _folderEntries.Count == 0;
        }

        if (_outlineHost.Tag is TextBlock outlineEmpty)
        {
            outlineEmpty.IsVisible = _outlineHost.IsVisible && _outline.Count == 0;
        }
    }

    private PreviewContext CreatePreviewContext() => new(
        PreviewPalette.Create(),
        _path is not null ? Path.GetDirectoryName(_path) : _folder,
        _services.Localization.Language,
        OpenLinkFromPreview,
        CopyCodeToClipboard,
        ToggleTaskFromPreview,
        block => _ = EditFrontMatterAsync(block),
        _readOnly || _editor.IsReadOnly,
        _services.RemoteImages,
        _services.LocalImages);

    private void OnPreviewPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        MarkPreviewUserScroll();
    }
}
