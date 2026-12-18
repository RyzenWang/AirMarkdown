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
    private Grid _rootGrid = null!;
    private Border _titleBar = null!;
    private Border _sidebar = null!;
    private Border _statusBar = null!;
    private Grid _bodyGrid = null!;
    private Border _editorHost = null!;
    private Border _previewHost = null!;
    private Border _mainCard = null!;
    private Grid _contentGrid = null!;
    private Border _splitHandle = null!;
    private Border _splitLine = null!;
    private Border _tabStripHost = null!;
    private Button _commandTrigger = null!;
    private Border _commandShortcutBadge = null!;
    private TextBlock _commandShortcutText = null!;
    private Button _sidebarToggleButton = null!;
    private Button _moreButton = null!;
    private Button _exportButton = null!;
    private Button _maxButton = null!;
    private Button _themeButton = null!;
    private Border _dropOverlay = null!;
    private Border _paletteScrim = null!;
    private TextBlock _dropText = null!;
    private Canvas _tipLayer = null!;
    private Border _tipBubble = null!;
    private TextBlock _tipText = null!;
    private Border _formatBar = null!;
    private TextBlock _emptyTitle = null!;
    private TextBlock _emptyHint = null!;
    private TextBlock _emptyShortcut = null!;
    private Border _emptyState = null!;
    private StackPanel _startRecentPanel = null!;
    private TextBlock _startRecentEmpty = null!;
    private TextBlock _folderNameText = null!;
    private TextBlock _folderPathText = null!;
    private Button _folderUpButton = null!;
    private StackPanel _folderEmptyPanel = null!;
    private TextBlock _folderEmptyText = null!;
    private Button _folderEmptyParentButton = null!;
    private TextBox _fileFilterBox = null!;
    private Border _recentButtonHost = null!;
    private Button _recentButton = null!;
    private IconVisual _recentChevron = null!;
    private TextBlock _statusText = null!;
    private Border _statusChip = null!;
    private Border _statusDot = null!;
    private TextBlock _pathText = null!;
    private TextBlock _lineColText = null!;
    private TextBlock _wordsText = null!;
    private TextBlock _charsText = null!;
    private TextBlock _encodingText = null!;
    private TextBlock _newlineText = null!;
    private TextBlock _viewText = null!;
    private Button _editToggle = null!;
    private Button _splitToggle = null!;
    private Button _previewToggle = null!;
    private Button _filesTab = null!;
    private Button _outlineTab = null!;
    private Button _recentTab = null!;
    private Button _searchTab = null!;
    private ListBox _fileList = null!;
    private ListBox _outlineList = null!;
    private Border _fileListHost = null!;
    private Border _outlineHost = null!;
    private Border _recentHost = null!;
    private Border _searchHost = null!;
    private StackPanel _recentPanel = null!;
    private TextBlock _recentEmptyText = null!;
    private TextBox _folderSearchBox = null!;
    private TextBlock _searchCountText = null!;
    private ToggleButton _searchCaseToggle = null!;
    private ToggleButton _searchWholeWordToggle = null!;
    private ToggleButton _searchRegexToggle = null!;
    private ListBox _searchResultsList = null!;
    private Border _sidebarResizeHandle = null!;
    private Border _sidebarResizeLine = null!;
    private Border _previewHeader = null!;
    private TextBlock _readingProgressText = null!;
    private Button _previewFocusButton = null!;
    private Border _previewEmpty = null!;
    private TextBlock _previewEmptyText = null!;
    private TextEditor _editor = null!;
    private ListBox _previewList = null!;
    private Canvas _preeditCanvas = null!;
    private TextBlock _preeditText = null!;
    private PreeditController _preedit = null!;
    private PreviewContext _previewContext = null!;
    private bool _splitDragging;
    private bool _updatingTableOfContents;

    internal Button RecentButtonForTest => _recentButton;

    internal Button CommandTriggerForTest => _commandTrigger;

    internal Grid RootGridForTest => _rootGrid;

    private void BuildUi()
    {
        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("54,40,*,30")
        };
        _rootGrid = root;

        _titleBar = BuildTitleBar();
        Grid.SetRow(_titleBar, 0);
        root.Children.Add(_titleBar);

        var tabStrip = BuildTabStrip();
        Grid.SetRow(tabStrip, 1);
        root.Children.Add(tabStrip);

        var body = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("236,10,*"),
            Margin = new Thickness(10, 0, 10, 10)
        };
        _bodyGrid = body;
        _sidebar = BuildSidebar();
        Grid.SetColumn(_sidebar, 0);
        body.Children.Add(_sidebar);

        _sidebarResizeHandle = new Border
        {
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.SizeWestEast),
            Child = _sidebarResizeLine = new Border
            {
                Width = 1,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Stretch,
                Background = ThemeResources.Brush("Border", Color.Parse("#D8E5F6")),
                Opacity = 0.7
            }
        };
        Grid.SetColumn(_sidebarResizeHandle, 1);
        _sidebarResizeHandle.PointerPressed += OnSidebarResizePressed;
        _sidebarResizeHandle.PointerMoved += OnSidebarResizeMoved;
        _sidebarResizeHandle.PointerReleased += OnSidebarResizeReleased;
        body.Children.Add(_sidebarResizeHandle);

        var content = BuildContent();
        Grid.SetColumn(content, 2);
        body.Children.Add(content);

        Grid.SetRow(body, 2);
        root.Children.Add(body);

        _statusBar = BuildStatusBar();
        Grid.SetRow(_statusBar, 3);
        root.Children.Add(_statusBar);

        // Catches the first click while the command palette is open, so clicking "outside"
        // dismisses the palette without also activating the title-bar button or a file row
        // underneath the pointer.
        _paletteScrim = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x24, 0x0B, 0x1B, 0x33)),
            IsVisible = false,
            ZIndex = 40
        };
        Grid.SetRowSpan(_paletteScrim, 4);
        _paletteScrim.PointerPressed += (_, e) =>
        {
            _commandPalette?.Close();
            e.Handled = true;
        };
        root.Children.Add(_paletteScrim);

        _dropOverlay = new Border
        {
            BorderBrush = ThemeResources.Brush("Coral", Color.Parse("#3473F2")),
            BorderThickness = new Thickness(2),
            Background = new SolidColorBrush(Color.FromArgb(0x14, 0x34, 0x73, 0xF2)),
            IsVisible = false,
            IsHitTestVisible = false,
            ZIndex = 50,
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(10),
            Child = _dropText = new TextBlock
            {
                Text = "松开以打开",
                FontSize = 18,
                FontWeight = FontWeight.SemiBold,
                Foreground = ThemeResources.Brush("Ink", Color.Parse("#17263B")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        LocalizationService.BindText(_dropText, "L.DropHint");
        root.Children.Add(_dropOverlay);

        // Hover hints are drawn here instead of using Avalonia ToolTip: opening a ToolTip
        // Popup throws InvalidCastException under NativeAOT.
        _tipLayer = new Canvas { IsHitTestVisible = false, ZIndex = 100 };
        Grid.SetRowSpan(_tipLayer, 4);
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
        ThemeResources.SetDynamic(_tipBubble, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(_tipBubble, Border.BorderBrushProperty, "Border");
        _tipLayer.Children.Add(_tipBubble);
        root.Children.Add(_tipLayer);
        HoverTip.Initialize(_tipLayer, _tipBubble, _tipText);
        root.AddHandler(PointerPressedEvent, (_, _) =>
        {
            HoverTip.Hide();
        }, RoutingStrategies.Tunnel);

        Content = root;
    }

    private Border BuildTitleBar()
    {
        var bar = new Border();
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
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(10),
            ClipToBounds = true,
            Child = new Image
            {
                Source = new Bitmap(AssetLoader.Open(new Uri("avares://AirMarkdown/Assets/airmarkdown.png"))),
                Stretch = Stretch.Uniform,
                Width = 30,
                Height = 30
            }
        };
        left.Children.Add(mark);
        var brand = Text("L.AppName");
        brand.Classes.Add("brand");
        left.Children.Add(brand);
        var version = new TextBlock
        {
            Text = AppServices.Version,
            FontSize = 9.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 0, 0, 0)
        };
        left.Children.Add(version);
        grid.Children.Add(left);

        _commandTrigger = BuildCommandTrigger();
        grid.Children.Add(_commandTrigger);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 2,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };

        _sidebarToggleButton = CreateIconButton("IconSidebar", "L.ToggleSidebar", ToggleSidebar, size: 17);
        HoverTip.Bind(_sidebarToggleButton, "L.ToggleSidebar");
        right.Children.Add(_sidebarToggleButton);

        _editToggle = CreateViewToggle("IconEdit", "L.Edit", () => SetViewMode(ViewEdit));
        _splitToggle = CreateViewToggle("IconSplit", "L.Split", () => SetViewMode(ViewSplit));
        _previewToggle = CreateViewToggle("IconPreview", "L.Preview", () => SetViewMode(ViewPreview));

        var viewGroup = new Border
        {
            CornerRadius = new CornerRadius(11),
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
        right.Children.Add(_exportButton);

        _themeButton = CreateIconButton("IconMoon", "L.Theme", ToggleTheme, size: 17);
        right.Children.Add(_themeButton);

        _moreButton = CreateIconButton("IconMore", "L.More", ShowMoreMenu, size: 17);
        right.Children.Add(_moreButton);

        if (OperatingSystem.IsWindows())
        {
            right.Children.Add(new Border
            {
                Width = 1,
                Height = 18,
                Margin = new Thickness(6, 0),
                Background = ThemeResources.Brush("Border", Color.Parse("#D8E5F6"))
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
            _maxButton = CreateWindowButton("IconMaximize", "L.Maximize", ToggleMaximize);
            _maxIcon = CreateIcon("IconMaximize", 14, "InkSecondary");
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

    private Button BuildCommandTrigger()
    {
        var trigger = new Button
        {
            Classes = { "commandTrigger" },
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Width = 336
        };

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            VerticalAlignment = VerticalAlignment.Center
        };
        var search = CreateIcon("IconSearch", 15, "Coral");
        search.Margin = new Thickness(0, 0, 8, 0);
        grid.Children.Add(search);

        var placeholder = new TextBlock
        {
            FontSize = 12.5,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(placeholder, TextBlock.ForegroundProperty, "InkSecondary");
        LocalizationService.BindText(placeholder, "L.CommandPlaceholder");
        Grid.SetColumn(placeholder, 1);
        grid.Children.Add(placeholder);

        var kbd = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(5, 2),
            VerticalAlignment = VerticalAlignment.Center
        };
        _commandShortcutBadge = kbd;
        _commandShortcutText = new TextBlock
        {
            Text = "Ctrl Shift P",
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = 9.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E"))
        };
        kbd.Child = _commandShortcutText;
        ThemeResources.SetDynamic(kbd, Border.BackgroundProperty, "SurfaceAlt");
        Grid.SetColumn(kbd, 2);
        grid.Children.Add(kbd);

        trigger.Content = grid;
        trigger.Click += (_, _) => OpenCommandPalette();
        HoverTip.Bind(trigger, "L.CommandPalette");
        LocalizationService.Bind(trigger, AutomationProperties.NameProperty, "L.CommandPalette");
        return trigger;
    }

    private Border BuildFormatBar()
    {
        var bar = new Border
        {
            Height = 40,
            Margin = new Thickness(10, 10, 4, 0),
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(3, 0)
        };
        ThemeResources.SetDynamic(bar, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(bar, Border.BorderBrushProperty, "Border");

        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Center
        };

        var heading = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = _services.Localization.T("L.Paragraph"), FontSize = 12, VerticalAlignment = VerticalAlignment.Center },
                    CreateIcon("IconChevronDown", 10, "InkSecondary")
                }
            },
            Height = 28,
            Padding = new Thickness(7, 0),
            MinWidth = 62,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7)
        };
        heading.Classes.Add("formatButton");
        HoverTip.Bind(heading, "L.Paragraph");
        heading.Click += (_, _) => ShowHeadingMenu(heading);
        panel.Children.Add(heading);

        panel.Children.Add(Separator());
        panel.Children.Add(FormatButton("B", "L.FormatBold", () => WrapSelection("**", "**"), bold: true));
        panel.Children.Add(FormatIconButton("IconItalic", "L.FormatItalic", () => WrapSelection("*", "*")));
        panel.Children.Add(FormatButton("S", "L.FormatStrikethrough", () => WrapSelection("~~", "~~"), strike: true));
        panel.Children.Add(FormatButton("</>", "L.FormatCode", () => WrapSelection("`", "`")));
        panel.Children.Add(FormatIconButton("IconLink", "L.FormatLink", InsertLink));
        panel.Children.Add(Separator());
        panel.Children.Add(FormatIconButton("IconList", "L.FormatBulletList", () => ToggleLinePrefix("- ")));
        panel.Children.Add(FormatIconButton("IconListOrdered", "L.FormatOrderedList", ToggleOrderedList));
        panel.Children.Add(FormatIconButton("IconTask", "L.FormatTask", ToggleTaskList));
        panel.Children.Add(FormatIconButton("IconQuote", "L.FormatQuote", () => ToggleLinePrefix("> ")));
        panel.Children.Add(Separator());
        panel.Children.Add(FormatIconButton("IconTable", "L.FormatTable", InsertTable));
        panel.Children.Add(FormatIconButton("IconImage", "L.FormatImage", () => _ = PickAndInsertImageAsync()));

        bar.Child = new ScrollViewer
        {
            Content = panel,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        return bar;
    }

    private Button FormatButton(
        string label,
        string tooltipKey,
        Action action,
        bool bold = false,
        bool italic = false,
        bool strike = false)
    {
        var text = new TextBlock
        {
            Text = label,
            FontSize = 12.5,
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            FontStyle = italic ? FontStyle.Italic : FontStyle.Normal,
            TextDecorations = strike ? TextDecorations.Strikethrough : null
        };
        if (italic)
        {
            text.FontFamily = new FontFamily("Georgia, Times New Roman");
            text.FontSize = 15;
        }

        var button = new Button
        {
            Content = text,
            Width = label.Length > 1 ? 36 : 28,
            Height = 27,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Classes.Add("formatButton");
        HoverTip.Bind(button, tooltipKey);
        LocalizationService.Bind(button, AutomationProperties.NameProperty, tooltipKey);
        button.Click += (_, _) =>
        {
            action();
            _editor.Focus();
        };
        return button;
    }

    private Button FormatIconButton(string iconKey, string tooltipKey, Action action)
    {
        var button = new Button
        {
            Content = CreateIcon(iconKey, 15, "InkSecondary"),
            Width = 28,
            Height = 27,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Classes.Add("formatButton");
        HoverTip.Bind(button, tooltipKey);
        LocalizationService.Bind(button, AutomationProperties.NameProperty, tooltipKey);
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
        Height = 17,
        Margin = new Thickness(4, 0),
        Opacity = 0.75,
        Background = ThemeResources.Brush("Border", Color.Parse("#D8E5F6"))
    };

    private Button SmallSidebarButton(string iconKey, string tooltipKey, Action action)
    {
        var button = CreateIconButton(iconKey, tooltipKey, action, size: 16);
        button.Width = 28;
        button.Height = 28;
        button.Content = CreateSidebarIcon(iconKey, 16);
        button.VerticalAlignment = VerticalAlignment.Center;
        return button;
    }

    private Border BuildSidebar()
    {
        var sidebar = new Border { HorizontalAlignment = HorizontalAlignment.Stretch };
        sidebar.Classes.Add("sidebar");

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*,Auto") };

        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(13, 12, 8, 6)
        };

        var workspace = new StackPanel { Spacing = 2 };
        var wsLine = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center
        };
        var folderIcon = CreateIcon("IconFolder", 15, "Coral");
        wsLine.Children.Add(folderIcon);
        _folderNameText = new TextBlock
        {
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 118
        };
        HoverTip.Attach(_folderNameText, _folder ?? _services.Localization.T("L.NoFolder"));
        wsLine.Children.Add(_folderNameText);
        _folderUpButton = new Button
        {
            Content = CreateIcon("IconArrowUp", 12, "InkTertiary"),
            Width = 20,
            Height = 20,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        _folderUpButton.Click += (_, _) => _ = OpenParentFolderAsync();
        HoverTip.Bind(_folderUpButton, "L.OpenParentFolder");
        LocalizationService.Bind(_folderUpButton, AutomationProperties.NameProperty, "L.OpenParentFolder");
        wsLine.Children.Add(_folderUpButton);
        workspace.Children.Add(wsLine);

        _folderPathText = new TextBlock
        {
            FontSize = 10,
            Margin = new Thickness(21, 0, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E"))
        };
        workspace.Children.Add(_folderPathText);
        header.Children.Add(workspace);

        var headerActions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 1,
            VerticalAlignment = VerticalAlignment.Top
        };
        headerActions.Children.Add(SmallSidebarButton("IconPlus", "L.NewFile", () => _ = NewFileAsync()));
        headerActions.Children.Add(SmallSidebarButton("IconFilePlus", "L.OpenFile", () => _ = PickAndOpenFileAsync()));
        headerActions.Children.Add(SmallSidebarButton("IconRefresh", "L.Refresh", () => _ = RefreshFolderAsync()));
        Grid.SetColumn(headerActions, 1);
        header.Children.Add(headerActions);
        grid.Children.Add(header);

        var tabs = new Border
        {
            Margin = new Thickness(10, 2, 10, 8),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(3)
        };
        ThemeResources.SetDynamic(tabs, Border.BackgroundProperty, "SurfaceAlt");
        var tabGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*,*,*") };
        _filesTab = SidebarTab("L.Files", 0);
        _outlineTab = SidebarTab("L.OutlineTab", 1);
        _recentTab = SidebarTab("L.RecentTab", 2);
        _searchTab = SidebarTab("L.SearchTab", 3);
        tabGrid.Children.Add(_filesTab);
        Grid.SetColumn(_outlineTab, 1);
        tabGrid.Children.Add(_outlineTab);
        Grid.SetColumn(_recentTab, 2);
        tabGrid.Children.Add(_recentTab);
        Grid.SetColumn(_searchTab, 3);
        tabGrid.Children.Add(_searchTab);
        tabs.Child = tabGrid;
        Grid.SetRow(tabs, 1);
        grid.Children.Add(tabs);

        var listHost = new Grid();
        Grid.SetRow(listHost, 2);

        var filesGrid = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        _fileFilterBox = new TextBox
        {
            Height = 30,
            FontSize = 12,
            Margin = new Thickness(8, 2, 8, 6),
            Padding = new Thickness(9, 3),
            CornerRadius = new CornerRadius(8)
        };
        ThemeResources.SetDynamic(_fileFilterBox, TextBox.BackgroundProperty, "SurfaceAlt");
        ThemeResources.SetDynamic(_fileFilterBox, TextBox.BorderBrushProperty, "Border");
        LocalizationService.Bind(_fileFilterBox, TextBox.PlaceholderTextProperty, "L.FileFilter");
        _fileFilterBox.TextChanged += OnFileFilterChanged;
        filesGrid.Children.Add(_fileFilterBox);

        _fileList = new ListBox
        {
            ItemsSource = _visibleFolderEntries,
            SelectionMode = SelectionMode.Multiple,
            ItemTemplate = new FuncDataTemplate<FolderEntry>(
                (entry, _) => BuildFolderRow(entry),
                supportsRecycling: true)
        };
        _fileList.Classes.Add("sidebar");
        _fileList.SelectionChanged += OnFileSelectionChanged;
        _fileList.KeyDown += OnFileListKeyDown;
        _fileList.AddHandler(PointerPressedEvent, OnFileListPointerPressed, RoutingStrategies.Tunnel);
        _fileList.AddHandler(PointerMovedEvent, OnFileListPointerMoved, RoutingStrategies.Tunnel);
        _fileList.AddHandler(PointerReleasedEvent, OnFileListPointerReleased, RoutingStrategies.Tunnel);

        _folderEmptyText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            VerticalAlignment = VerticalAlignment.Top
        };
        LocalizationService.BindText(_folderEmptyText, "L.FolderEmpty");
        var emptyParentContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center
        };
        emptyParentContent.Children.Add(CreateIcon("IconArrowUp", 13, "InkSecondary"));
        emptyParentContent.Children.Add(Text("L.OpenParentFolder"));
        _folderEmptyParentButton = new Button
        {
            Content = emptyParentContent,
            Height = 32,
            Padding = new Thickness(10, 0),
            HorizontalAlignment = HorizontalAlignment.Left,
            HorizontalContentAlignment = HorizontalAlignment.Left
        };
        _folderEmptyParentButton.Classes.Add("ghost");
        _folderEmptyParentButton.Click += (_, _) => _ = OpenParentFolderAsync();
        _folderEmptyPanel = new StackPanel
        {
            Spacing = 10,
            Margin = new Thickness(14, 8, 14, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        _folderEmptyPanel.Children.Add(_folderEmptyText);
        _folderEmptyPanel.Children.Add(_folderEmptyParentButton);

        _fileListHost = new Border { Child = _fileList };
        var filesBody = new Grid();
        filesBody.Children.Add(_fileListHost);
        filesBody.Children.Add(_folderEmptyPanel);
        Grid.SetRow(filesBody, 1);
        filesGrid.Children.Add(filesBody);
        listHost.Children.Add(filesGrid);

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
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            Margin = new Thickness(14, 8, 14, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        LocalizationService.BindText(emptyOutline, "L.NoOutline");
        _outlineHost = new Border { Child = _outlineList, IsVisible = false };
        var outlineGrid = new Grid();
        outlineGrid.Children.Add(_outlineHost);
        outlineGrid.Children.Add(emptyOutline);
        _outlineHost.Tag = emptyOutline;
        listHost.Children.Add(outlineGrid);

        _recentHost = BuildRecentPanel();
        listHost.Children.Add(_recentHost);

        _searchHost = BuildSearchPanel();
        listHost.Children.Add(_searchHost);

        grid.Children.Add(listHost);

        var footer = new Border
        {
            Padding = new Thickness(7, 5),
            BorderThickness = new Thickness(0, 1, 0, 0)
        };
        ThemeResources.SetDynamic(footer, Border.BorderBrushProperty, "Border");
        _recentButton = new Button
        {
            Height = 30,
            Padding = new Thickness(6, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            CornerRadius = new CornerRadius(8)
        };
        var recentRow = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var clock = CreateIcon("IconHistory", 15, "InkSecondary");
        clock.Margin = new Thickness(0, 0, 8, 0);
        clock.VerticalAlignment = VerticalAlignment.Center;
        recentRow.Children.Add(clock);
        var recentLabel = Text("L.RecentFiles");
        recentLabel.FontSize = 12;
        recentLabel.VerticalAlignment = VerticalAlignment.Center;
        ThemeResources.SetDynamic(recentLabel, TextBlock.ForegroundProperty, "InkSecondary");
        Grid.SetColumn(recentLabel, 1);
        recentRow.Children.Add(recentLabel);
        var chevron = CreateIcon("IconChevronRight", 12, "InkTertiary");
        _recentChevron = chevron;
        chevron.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(chevron, 2);
        recentRow.Children.Add(chevron);
        _recentButton.Content = recentRow;
        _recentButton.Click += (_, _) => ShowRecentFlyout();
        footer.Child = _recentButton;
        Grid.SetRow(footer, 3);
        grid.Children.Add(footer);
        _recentButtonHost = footer;

        sidebar.Child = grid;
        return sidebar;
    }

    private Button SidebarTab(string key, int mode)
    {
        var button = new Button
        {
            Content = Text(key),
            Height = 25,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(7),
            FontSize = 11.5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Click += (_, _) => SetSidebarMode(mode);
        return button;
    }

    private Border BuildRecentPanel()
    {
        _recentPanel = new StackPanel { Spacing = 1, Margin = new Thickness(5, 3, 5, 8) };
        _recentEmptyText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            Margin = new Thickness(14, 8, 14, 0),
            VerticalAlignment = VerticalAlignment.Top
        };
        LocalizationService.BindText(_recentEmptyText, "L.NoRecent");

        var grid = new Grid();
        grid.Children.Add(new ScrollViewer
        {
            Content = _recentPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        grid.Children.Add(_recentEmptyText);
        return new Border { Child = grid, IsVisible = false };
    }

    private Border BuildSearchPanel()
    {
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*"),
            Margin = new Thickness(8, 0, 8, 6)
        };

        _folderSearchBox = new TextBox
        {
            Height = 32,
            FontSize = 12.5,
            Padding = new Thickness(9, 4),
            CornerRadius = new CornerRadius(8)
        };
        ThemeResources.SetDynamic(_folderSearchBox, TextBox.BackgroundProperty, "SurfaceAlt");
        ThemeResources.SetDynamic(_folderSearchBox, TextBox.BorderBrushProperty, "Border");
        LocalizationService.Bind(_folderSearchBox, TextBox.PlaceholderTextProperty, "L.SearchPlaceholder");
        _folderSearchBox.TextChanged += OnFolderSearchChanged;
        grid.Children.Add(_folderSearchBox);

        var options = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 4,
            Margin = new Thickness(0, 6, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        _searchCaseToggle = SearchOption("Aa", "L.SearchMatchCase");
        _searchWholeWordToggle = SearchOption("W", "L.SearchWholeWord");
        _searchRegexToggle = SearchOption(".*", "L.SearchRegex");
        foreach (var toggle in new[] { _searchCaseToggle, _searchWholeWordToggle, _searchRegexToggle })
        {
            toggle.Click += (_, _) => { _folderSearchDebounce.Stop(); _folderSearchDebounce.Start(); };
            options.Children.Add(toggle);
        }

        _searchCountText = new TextBlock
        {
            FontSize = 10.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        options.Children.Add(_searchCountText);
        Grid.SetRow(options, 1);
        grid.Children.Add(options);

        _searchResultsList = new ListBox
        {
            ItemsSource = _searchHits,
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new FuncDataTemplate<FolderSearchHit>(
                (hit, _) => BuildSearchResultRow(hit),
                supportsRecycling: true)
        };
        _searchResultsList.Classes.Add("sidebar");
        _searchResultsList.SelectionChanged += OnSearchResultSelectionChanged;
        Grid.SetRow(_searchResultsList, 3);
        grid.Children.Add(_searchResultsList);

        _folderSearchDebounce.Tick += OnFolderSearchDebounceTick;
        return new Border { Child = grid, IsVisible = false };
    }

    private ToggleButton SearchOption(string label, string tooltipKey)
    {
        var toggle = new ToggleButton
        {
            Content = new TextBlock
            {
                Text = label,
                FontSize = 10,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default)
            },
            Height = 23,
            MinWidth = 26,
            Padding = new Thickness(4, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        HoverTip.Bind(toggle, tooltipKey);
        LocalizationService.Bind(toggle, AutomationProperties.NameProperty, tooltipKey);
        return toggle;
    }

    private Control BuildSearchResultRow(FolderSearchHit hit)
    {
        var wrap = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        top.Children.Add(new TextBlock
        {
            Text = Path.GetFileName(hit.Path),
            FontSize = 12,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        });
        var line = new TextBlock
        {
            Text = ":" + hit.LineNumber,
            FontSize = 10.5,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetColumn(line, 1);
        top.Children.Add(line);
        wrap.Children.Add(top);
        wrap.Children.Add(new TextBlock
        {
            Text = hit.LineText.Trim(),
            FontSize = 10.5,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87")),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        return wrap;
    }

    private Control BuildFolderRow(FolderEntry entry)
    {
        var row = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            Margin = new Thickness(entry.Depth * 13, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };

        if (entry.IsDirectory)
        {
            var toggle = new Border
            {
                Width = 18,
                Height = 22,
                Background = Brushes.Transparent,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand),
                Tag = entry.FullPath,
                Child = CreateIcon(entry.IsExpanded ? "IconChevronDown" : "IconChevronRight", 10, "InkTertiary")
            };
            toggle.Classes.Add("folderToggle");
            row.Children.Add(toggle);
        }
        else
        {
            row.Children.Add(new Border { Width = 18, Height = 22 });
        }

        var icon = CreateIcon(entry.IsDirectory ? "IconFolder" : "IconDocument", 14,
            entry.IsDirectory ? "InkTertiary" : "InkSecondary");
        row.Children.Add(icon);
        row.Children.Add(new TextBlock
        {
            Text = entry.Name,
            FontSize = 12.5,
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
            FontSize = 12.5,
            Margin = new Thickness((Math.Clamp(item.Level, 1, 6) - 1) * 12, 0, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center
        };
    }

    private Border BuildPreviewHeader()
    {
        var header = new Border
        {
            Height = 40,
            Margin = new Thickness(22, 8, 16, 0)
        };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto") };
        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center
        };
        var label = Text("L.Preview");
        label.FontSize = 10.5;
        label.FontWeight = FontWeight.SemiBold;
        label.LetterSpacing = 1.2;
        ThemeResources.SetDynamic(label, TextBlock.ForegroundProperty, "InkTertiary");
        left.Children.Add(label);

        var dot = new Border
        {
            Width = 5,
            Height = 5,
            CornerRadius = new CornerRadius(3),
            Background = ThemeResources.Brush("Teal", Color.Parse("#0B8AA4")),
            VerticalAlignment = VerticalAlignment.Center
        };
        left.Children.Add(dot);
        var sync = Text("L.LiveSync");
        sync.FontSize = 10;
        ThemeResources.SetDynamic(sync, TextBlock.ForegroundProperty, "InkTertiary");
        sync.VerticalAlignment = VerticalAlignment.Center;
        left.Children.Add(sync);
        grid.Children.Add(left);

        _readingProgressText = new TextBlock
        {
            Text = "0%",
            FontSize = 10,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 0, 10, 0)
        };
        Grid.SetColumn(_readingProgressText, 2);
        grid.Children.Add(_readingProgressText);

        _previewFocusButton = CreateIconButton("IconFocus", "L.FocusModePlain", ToggleFocusMode, size: 14);
        _previewFocusButton.Width = 27;
        _previewFocusButton.Height = 27;
        _previewFocusButton.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(_previewFocusButton, 3);
        _previewFocusButton.Margin = new Thickness(0);
        grid.Children.Add(_previewFocusButton);

        header.Child = grid;
        return header;
    }

    private Control BuildContent()
    {
        _contentGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("1*,8,1*"),
            Margin = new Thickness(0)
        };

        _editor = BuildEditor();

        var editorGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*")
        };
        _formatBar = BuildFormatBar();
        Grid.SetRow(_formatBar, 0);
        editorGrid.Children.Add(_formatBar);

        var editorBody = new Grid();
        Grid.SetRow(editorBody, 1);
        editorGrid.Children.Add(editorBody);

        editorBody.Children.Add(_editor);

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
            Foreground = ThemeResources.Brush("Ink", Color.Parse("#17263B")),
            Background = ThemeResources.Brush("EditorBackground", Color.Parse("#FFFFFF")),
            TextDecorations = Avalonia.Media.TextDecorations.Underline
        };
        _preeditCanvas.Children.Add(_preeditText);
        editorBody.Children.Add(_preeditCanvas);

        BuildContextToolbar();
        editorBody.Children.Add(_contextCanvas);

        _findBar = BuildFindBar();
        editorBody.Children.Add(_findBar);

        _editorHost = new Border
        {
            Child = editorGrid,
            Background = ThemeResources.Brush("EditorBackground", Color.Parse("#FFFFFF")),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            ClipToBounds = true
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
            Background = ThemeResources.Brush("Border", Color.Parse("#D8E5F6")),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Stretch
        };
        _splitHandle.Child = _splitLine;
        _splitHandle.PointerPressed += OnSplitPointerPressed;
        _splitHandle.PointerMoved += OnSplitPointerMoved;
        _splitHandle.PointerReleased += OnSplitPointerReleased;
        _splitHandle.DoubleTapped += (_, _) => SetSplitRatio(0.5);
        _splitHandle.PointerEntered += (_, _) =>
            _splitLine.Background = ThemeResources.Brush("BorderStrong", Color.Parse("#B8CDEB"));
        _splitHandle.PointerExited += (_, _) =>
            _splitLine.Background = ThemeResources.Brush("Border", Color.Parse("#D8E5F6"));
        Grid.SetColumn(_splitHandle, 1);
        _contentGrid.Children.Add(_splitHandle);

        var previewGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*")
        };
        _previewHeader = BuildPreviewHeader();
        Grid.SetRow(_previewHeader, 0);
        previewGrid.Children.Add(_previewHeader);

        _previewContext = CreatePreviewContext();
        _previewList = new ListBox
        {
            ItemsSource = _blocks,
            Padding = new Thickness(34, 6, 34, 44),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            ItemTemplate = new FuncDataTemplate<MarkdownBlock>(
                (block, _) => block is null ? new Border() : new PreviewBlockView(block, _previewContext),
                supportsRecycling: false),
            SelectionMode = SelectionMode.Single
        };
        _previewList.Classes.Add("preview");
        _previewList.AddHandler(PointerWheelChangedEvent, OnPreviewPointerWheel, RoutingStrategies.Tunnel);
        Grid.SetRow(_previewList, 1);
        previewGrid.Children.Add(_previewList);

        _previewEmpty = BuildPreviewEmpty();
        Grid.SetRow(_previewEmpty, 1);
        previewGrid.Children.Add(_previewEmpty);

        _previewHost = new Border
        {
            Child = previewGrid,
            Background = ThemeResources.Brush("PreviewBackground", Color.Parse("#FBFDFF")),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            ClipToBounds = true
        };
        _previewHost.Classes.Add("previewHost");
        Grid.SetColumn(_previewHost, 2);
        _contentGrid.Children.Add(_previewHost);

        _mainCard = new Border { Child = _contentGrid };
        _mainCard.Classes.Add("mainCard");
        _mainCard.ClipToBounds = true;

        var wrapper = new Grid();
        wrapper.Children.Add(_mainCard);

        _emptyState = BuildEmptyState();
        _emptyState.IsVisible = true;
        wrapper.Children.Add(_emptyState);
        return wrapper;
    }

    private TextEditor BuildEditor()
    {
        var editor = new TextEditor
        {
            Document = new TextDocument(),
            ShowLineNumbers = _services.Settings.ShowLineNumbers,
            WordWrap = _services.Settings.WordWrap && _services.Settings.EditorFontSize > 0,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = _services.Settings.EditorFontSize,
            Foreground = ThemeResources.Brush("Ink", Color.Parse("#17263B")),
            Background = Brushes.Transparent,
            Padding = new Thickness(_services.Settings.ShowLineNumbers ? 8 : 20, 10, 20, 40),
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
        editor.Options.LineHeightFactor = _services.Settings.EditorLineHeight;

        editor.TextArea.CaretBrush = ThemeResources.Brush("Ink", Color.Parse("#17263B"));
        editor.TextArea.SelectionBrush = ThemeResources.Brush("Selection", Color.FromArgb(0x44, 0x34, 0x73, 0xF2));
        editor.TextArea.SelectionForeground = null;
        editor.TextArea.SelectionCornerRadius = 2;

        MarkdownHighlighting.Apply(editor, _services.Theme.IsDark);
        _paragraphRenderer = new CurrentParagraphRenderer();
        editor.TextArea.TextView.BackgroundRenderers.Add(_paragraphRenderer);

        _preedit = new PreeditController(editor.TextArea, OnPreeditChanged);
        _preedit.Attach();
        return editor;
    }

    private Border BuildEmptyState()
    {
        var content = new StackPanel
        {
            Spacing = 0,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 610,
            Margin = new Thickness(32)
        };

        var kicker = new TextBlock
        {
            Text = "AIRMARKDOWN",
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = 10,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 2.5,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        ThemeResources.SetDynamic(kicker, TextBlock.ForegroundProperty, "Coral");
        content.Children.Add(kicker);

        _emptyTitle = Text("L.StartTitle");
        _emptyTitle.FontSize = 32;
        _emptyTitle.FontWeight = FontWeight.Bold;
        _emptyTitle.TextWrapping = TextWrapping.Wrap;
        _emptyTitle.TextAlignment = TextAlignment.Center;
        _emptyTitle.Margin = new Thickness(0, 10, 0, 0);
        content.Children.Add(_emptyTitle);

        _emptyHint = Text("L.StartHint");
        _emptyHint.FontSize = 14;
        _emptyHint.Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"));
        _emptyHint.TextWrapping = TextWrapping.Wrap;
        _emptyHint.TextAlignment = TextAlignment.Center;
        _emptyHint.Margin = new Thickness(0, 8, 0, 0);
        content.Children.Add(_emptyHint);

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
        content.Children.Add(actions);

        _emptyShortcut = new TextBlock
        {
            Text = "Ctrl+O  ·  Ctrl+Shift+O  ·  Ctrl+Shift+P",
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = 11,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 14, 0, 0)
        };
        content.Children.Add(_emptyShortcut);

        var recentHead = new TextBlock
        {
            Text = _services.Localization.T("L.RecentFiles"),
            FontSize = 10.5,
            FontWeight = FontWeight.SemiBold,
            LetterSpacing = 1.3,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(8, 28, 0, 6)
        };
        content.Children.Add(recentHead);

        _startRecentEmpty = new TextBlock
        {
            Text = _services.Localization.T("L.NoRecent"),
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        content.Children.Add(_startRecentEmpty);

        _startRecentPanel = new StackPanel { Spacing = 2 };
        var recentScroll = new ScrollViewer
        {
            Content = _startRecentPanel,
            MaxHeight = 180,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        content.Children.Add(recentScroll);

        var page = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            Child = new ScrollViewer { Content = content, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
        };
        ThemeResources.SetDynamic(page, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(page, Border.BorderBrushProperty, "Border");
        page.Classes.Add("mainCard");
        return page;
    }

    private Border BuildPreviewEmpty()
    {
        _previewEmptyText = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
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
        var bar = new Border();
        bar.Classes.Add("statusbar");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(16, 0, 16, 0)
        };

        var left = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center
        };

        _statusChip = new Border
        {
            Height = 22,
            Padding = new Thickness(8, 0),
            CornerRadius = new CornerRadius(999)
        };
        ThemeResources.SetDynamic(_statusChip, Border.BackgroundProperty, "SurfaceAlt");
        var chipContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 5,
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusDot = new Border
        {
            Width = 6,
            Height = 6,
            CornerRadius = new CornerRadius(4),
            Background = ThemeResources.Brush("Teal", Color.Parse("#0B8AA4")),
            VerticalAlignment = VerticalAlignment.Center
        };
        _statusText = new TextBlock
        {
            FontSize = 11,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87")),
            VerticalAlignment = VerticalAlignment.Center
        };
        chipContent.Children.Add(_statusDot);
        chipContent.Children.Add(_statusText);
        _statusChip.Child = chipContent;
        left.Children.Add(_statusChip);

        _pathText = new TextBlock
        {
            FontSize = 11,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 460,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(4, 0, 0, 0)
        };
        left.Children.Add(_pathText);
        grid.Children.Add(left);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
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

        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        bar.Child = grid;
        return bar;
    }

    private static TextBlock StatusText() => new()
    {
        FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
        FontSize = 11,
        Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
        VerticalAlignment = VerticalAlignment.Center
    };

    private Button CreateViewToggle(string iconKey, string tooltipKey, Action onClick)
    {
        var button = new Button
        {
            Content = CreateIcon(iconKey, 16),
            Width = 28,
            Height = 28,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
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

    private static IconVisual CreateIcon(string geometryKey, double size, string brushKey = "Ink") =>
        new(geometryKey, size, brushKey);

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
        _maxIcon.Path.Data = ThemeResources.Geometry(key);
        _maxButton.Content = _maxIcon;
        HoverTip.SetText(
            _maxButton,
            _services.Localization.T(WindowState == WindowState.Maximized ? "L.RestoreWindow" : "L.Maximize"));
    }

    private IconVisual _maxIcon = null!;

    private void RefreshStartRecentPanel()
    {
        if (_startRecentPanel is null)
        {
            return;
        }

        _startRecentPanel.Children.Clear();
        var added = 0;
        foreach (var path in _services.Settings.RecentFiles.ToArray())
        {
            if (!File.Exists(path))
            {
                _services.Settings.ForgetFile(path);
                continue;
            }

            _startRecentPanel.Children.Add(BuildRecentPanelItem(path));
            added++;
            if (added >= 6)
            {
                break;
            }
        }

        if (_startRecentEmpty is not null)
        {
            _startRecentEmpty.IsVisible = added == 0;
        }
    }

    private PreviewContext CreatePreviewContext()
    {
        _renderedWrapCodeBlocks = _services.Settings.WrapCodeBlocks;
        return new PreviewContext(
            PreviewPalette.Create(),
            _path is not null ? Path.GetDirectoryName(_path) : _folder,
            _services.Localization.Language,
            OpenLinkFromPreview,
            CopyCodeToClipboard,
            ToggleTaskFromPreview,
            block => _ = EditFrontMatterAsync(block),
            _readOnly || _editor.IsReadOnly,
            _services.RemoteImages,
            _services.LocalImages,
            OnPreviewImageZoom,
            _services.Settings.WrapCodeBlocks);
    }

    private void OnPreviewPointerWheel(object? sender, PointerWheelEventArgs e)
    {
        MarkPreviewUserScroll();
    }
}
