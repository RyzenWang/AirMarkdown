using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.VisualTree;
using AirMarkdown.App.Services;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;
using AvaloniaShape = Avalonia.Controls.Shapes.Shape;

namespace AirMarkdown.App.Views;

/// <summary>
/// Concept A: a rail with 外观 / 编辑器 / 行为 on the left and one focused page on the right.
/// Every setting applies immediately and is saved through AppServices.
/// </summary>
public sealed class SettingsWindow : Window
{
    private const string AccentFallback = "#3473F2";
    private const string InkFallback = "#17263B";
    private const string InkSecondaryFallback = "#5D6F87";
    private const string InkTertiaryFallback = "#66788E";

    private readonly AppServices _services;
    private readonly List<Action> _refreshActions = [];
    private readonly List<NavEntry> _navEntries = [];
    private readonly Grid _pages = new();

    private TextBlock _previewText = null!;
    private NumericUpDown _fontSize = null!;
    private NumericUpDown _lineHeight = null!;
    private Border _shell = null!;
    private Border _rail = null!;
    private ScrollViewer _pageScroll = null!;
    private StackPanel _appearancePage = null!;
    private StackPanel _editorPage = null!;
    private StackPanel _behaviorPage = null!;
    private int _section;

    private sealed record NavEntry(
        Button Button,
        Border IconHost,
        AvaloniaPath Icon,
        TextBlock Label,
        int Section);

    internal SettingsWindow(AppServices services)
    {
        _services = services;
        Title = services.Localization.T("L.SettingsTitle");
        Width = 760;
        Height = 720;
        MinWidth = 700;
        MinHeight = 660;
        CanResize = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ConfigureWindowChrome();
        SetWindowIcon();

        _fontSize = new NumericUpDown
        {
            Minimum = 9,
            Maximum = 36,
            Increment = 1,
            Value = (decimal)services.Settings.EditorFontSize,
            FormatString = "0",
            ShowButtonSpinner = false,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextAlignment = TextAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        _lineHeight = new NumericUpDown
        {
            Minimum = 1.2m,
            Maximum = 2.0m,
            Increment = 0.05m,
            Value = (decimal)services.Settings.EditorLineHeight,
            FormatString = "0.00",
            ShowButtonSpinner = false,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextAlignment = TextAlignment.Center,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };

        var root = new Grid { Margin = new Thickness(8) };
        _shell = new Border
        {
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            ClipToBounds = true,
            BoxShadow = BoxShadows.Parse("0 18 48 0 #29488F29")
        };
        var shellGrid = new Grid
        {
            RowDefinitions = new RowDefinitions("44,*")
        };
        var titleBar = BuildTitleBar();
        titleBar.IsVisible = OperatingSystem.IsWindows();
        shellGrid.Children.Add(titleBar);

        var body = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("206,*")
        };
        _rail = BuildRail();
        body.Children.Add(_rail);

        var main = new Grid
        {
            RowDefinitions = new RowDefinitions("*,Auto"),
            Margin = new Thickness(30, 18, 30, 0)
        };
        Grid.SetColumn(main, 1);
        body.Children.Add(main);

        _appearancePage = BuildAppearancePage();
        _editorPage = BuildEditorPage();
        _behaviorPage = BuildBehaviorPage();
        _pages.Children.Add(_appearancePage);
        _pages.Children.Add(_editorPage);
        _pages.Children.Add(_behaviorPage);

        _pageScroll = new ScrollViewer
        {
            Content = _pages,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        main.Children.Add(_pageScroll);

        var footer = BuildFooter();
        Grid.SetRow(footer, 1);
        main.Children.Add(footer);

        Grid.SetRow(body, 1);
        shellGrid.Children.Add(body);
        _shell.Child = shellGrid;
        root.Children.Add(_shell);
        Content = root;

        _fontSize.ValueChanged += (_, _) =>
        {
            if (_fontSize.Value is { } value)
            {
                services.Settings.EditorFontSize = Math.Clamp((double)value, 9, 36);
                UpdateSample();
                services.SaveSettings();
            }
        };
        _lineHeight.ValueChanged += (_, _) =>
        {
            if (_lineHeight.Value is { } value)
            {
                services.Settings.EditorLineHeight = Math.Clamp((double)value, 1.2, 2.0);
                UpdateSample();
                services.SaveSettings();
            }
        };

        services.Localization.LanguageChanged += OnLanguageChanged;
        services.Theme.Changed += OnThemeChanged;
        Closed += (_, _) =>
        {
            services.Localization.LanguageChanged -= OnLanguageChanged;
            services.Theme.Changed -= OnThemeChanged;
        };
        Opened += (_, _) => _navEntries[0].Button.Focus();

        ApplyChromeTheme();
        SelectSection(0);
        UpdateSample();
        RefreshStates();
    }

    public static Task ShowAsync(Window owner, AppServices services)
    {
        var dialog = new SettingsWindow(services);
        return dialog.ShowDialog(owner);
    }

    internal int SelectedSectionForTest => _section;

    internal void SelectSectionForTest(int section) => SelectSection(section);

    internal NumericUpDown FontSizeForTest => _fontSize;

    internal NumericUpDown LineHeightForTest => _lineHeight;

    private void ConfigureWindowChrome()
    {
        if (OperatingSystem.IsWindows())
        {
            WindowDecorations = Avalonia.Controls.WindowDecorations.None;
            ExtendClientAreaToDecorationsHint = false;
            ExtendClientAreaTitleBarHeightHint = 0;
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
            using var stream = AssetLoader.Open(new Uri("avares://AirMarkdown/Assets/airmarkdown.png"));
            Icon = new WindowIcon(stream);
        }
        catch
        {
            // The icon is cosmetic; a missing asset must not stop the settings dialog.
        }
    }

    private void ApplyChromeTheme()
    {
        var dark = _services.Theme.IsDark;
        Background = new SolidColorBrush(Color.Parse(dark ? "#0A1425" : "#DCEAFB"));
        _shell.Background = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.Parse(dark ? "#0B1729" : "#FBFDFF"), 0),
                new GradientStop(Color.Parse(dark ? "#071120" : "#F1F7FF"), 1)
            }
        };
        _shell.BorderBrush = new SolidColorBrush(Color.Parse(dark ? "#1D2F49" : "#C7DAF2"));
        if (_rail is not null)
        {
            _rail.Background = new SolidColorBrush(dark
                ? Color.FromArgb(0xB0, 16, 29, 50)
                : Color.FromArgb(0x8F, 255, 255, 255));
            _rail.BorderBrush = new SolidColorBrush(dark
                ? Color.Parse("#1D2F49")
                : Color.FromArgb(0xCC, 216, 229, 246));
        }
    }

    private void OnThemeChanged(object? sender, EventArgs e) => ApplyChromeTheme();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Title = _services.Localization.T("L.SettingsTitle");
        if (_previewText is not null)
        {
            _previewText.Text = SampleText();
        }

        RefreshStates();
    }

    private Border BuildTitleBar()
    {
        var bar = new Border
        {
            Height = 44,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0)
        };
        bar.PointerPressed += OnTitleBarPointerPressed;

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var brand = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(16, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        brand.Children.Add(new Border
        {
            Width = 23,
            Height = 23,
            CornerRadius = new CornerRadius(7),
            ClipToBounds = true,
            Child = new Image
            {
                Source = new Avalonia.Media.Imaging.Bitmap(AssetLoader.Open(new Uri("avares://AirMarkdown/Assets/airmarkdown.png"))),
                Stretch = Stretch.Uniform,
                Width = 23,
                Height = 23
            }
        });
        var appName = Text("L.AppName");
        appName.FontSize = 13;
        appName.FontWeight = FontWeight.SemiBold;
        appName.VerticalAlignment = VerticalAlignment.Center;
        brand.Children.Add(appName);
        var separator = new TextBlock
        {
            Text = "·",
            FontSize = 13,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse(InkSecondaryFallback)),
            VerticalAlignment = VerticalAlignment.Center
        };
        brand.Children.Add(separator);
        var title = Text("L.SettingsTitle");
        title.FontSize = 12.5;
        title.FontWeight = FontWeight.Medium;
        title.VerticalAlignment = VerticalAlignment.Center;
        ThemeResources.SetDynamic(title, TextBlock.ForegroundProperty, "InkSecondary");
        brand.Children.Add(title);
        grid.Children.Add(brand);

        var close = new Button
        {
            Content = Glyph("IconClose", 14, "InkSecondary"),
            Classes = { "windowButton" },
            Width = 46,
            Height = 44
        };
        LocalizationService.Bind(close, AutomationProperties.NameProperty, "L.Close");
        close.Click += (_, _) => Close();
        Grid.SetColumn(close, 1);
        grid.Children.Add(close);

        bar.Child = grid;
        return bar;
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (e.Source is Visual source &&
            (source is Button || source.GetVisualAncestors().Any(ancestor => ancestor is Button)))
        {
            return;
        }

        if (e.ClickCount == 1)
        {
            BeginMoveDrag(e);
        }
    }

    private Border BuildRail()
    {
        var rail = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 0),
            Padding = new Thickness(14, 18, 14, 16)
        };
        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,Auto,Auto,*,Auto")
        };

        var heading = Text("L.SettingsTitle");
        heading.FontSize = 23;
        heading.FontWeight = FontWeight.SemiBold;
        heading.Margin = new Thickness(10, 0, 10, 3);
        grid.Children.Add(heading);

        var subtitle = Text("L.SettingsRailSubtitle");
        subtitle.FontSize = 11.5;
        subtitle.Margin = new Thickness(10, 0, 10, 22);
        ThemeResources.SetDynamic(subtitle, TextBlock.ForegroundProperty, "InkTertiary");
        Grid.SetRow(subtitle, 1);
        grid.Children.Add(subtitle);

        var nav = new StackPanel { Spacing = 4 };
        nav.Children.Add(BuildNavItem(0, "IconPalette", "L.Appearance", "L.SettingsNavAppearanceDesc"));
        nav.Children.Add(BuildNavItem(1, "IconEdit", "L.Editor", "L.SettingsNavEditorDesc"));
        nav.Children.Add(BuildNavItem(2, "IconSave", "L.Behavior", "L.SettingsNavBehaviorDesc"));
        Grid.SetRow(nav, 2);
        grid.Children.Add(nav);

        var saved = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(10, 0, 10, 2),
            VerticalAlignment = VerticalAlignment.Bottom
        };
        var dotHost = new Border
        {
            Width = 15,
            Height = 15,
            CornerRadius = new CornerRadius(7.5),
            Background = new SolidColorBrush(Color.FromArgb(0x1A, 0x2F, 0x9E, 0x74)),
            Child = new Border
            {
                Width = 7,
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = new SolidColorBrush(Color.Parse("#2F9E74")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        saved.Children.Add(dotHost);
        var savedText = Text("L.SettingsRailSaved");
        savedText.FontSize = 11;
        savedText.VerticalAlignment = VerticalAlignment.Center;
        ThemeResources.SetDynamic(savedText, TextBlock.ForegroundProperty, "InkTertiary");
        saved.Children.Add(savedText);
        Grid.SetRow(saved, 4);
        grid.Children.Add(saved);

        rail.Child = grid;
        return rail;
    }

    private Button BuildNavItem(int section, string iconKey, string labelKey, string descriptionKey)
    {
        var iconHost = new Border
        {
            Width = 30,
            Height = 30,
            CornerRadius = new CornerRadius(9),
            BorderThickness = new Thickness(1),
            Child = Glyph(iconKey, 16, "InkSecondary")
        };
        var icon = (AvaloniaPath)iconHost.Child!;
        var label = Text(labelKey);
        label.FontSize = 13.5;
        label.FontWeight = FontWeight.SemiBold;
        var desc = Text(descriptionKey);
        desc.FontSize = 10.5;
        desc.Margin = new Thickness(0, 2, 0, 0);
        ThemeResources.SetDynamic(desc, TextBlock.ForegroundProperty, "InkTertiary");
        var copy = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        copy.Children.Add(label);
        copy.Children.Add(desc);

        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 11,
            Margin = new Thickness(11)
        };
        content.Children.Add(iconHost);
        Grid.SetColumn(copy, 1);
        content.Children.Add(copy);

        var button = new Button
        {
            Content = content,
            Padding = new Thickness(0),
            MinHeight = 0,
            BorderThickness = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            CornerRadius = new CornerRadius(12),
            Background = Brushes.Transparent
        };
        button.Click += (_, _) => SelectSection(section);
        _navEntries.Add(new NavEntry(button, iconHost, icon, label, section));
        return button;
    }

    private void SelectSection(int section)
    {
        _section = Math.Clamp(section, 0, 2);
        _appearancePage.IsVisible = _section == 0;
        _editorPage.IsVisible = _section == 1;
        _behaviorPage.IsVisible = _section == 2;
        _pageScroll.Offset = new Vector(0, 0);

        foreach (var entry in _navEntries)
        {
            var active = entry.Section == _section;
            if (active)
            {
                ThemeResources.SetDynamic(entry.Button, Button.BackgroundProperty, "Surface");
                ThemeResources.SetDynamic(entry.IconHost, Border.BackgroundProperty, "CoralSoft");
                ThemeResources.SetDynamic(entry.IconHost, Border.BorderBrushProperty, "CoralSoft");
                ThemeResources.SetDynamic(entry.Icon, AvaloniaShape.StrokeProperty, "Coral");
                ThemeResources.SetDynamic(entry.Label, TextBlock.ForegroundProperty, "Ink");
            }
            else
            {
                entry.Button.Background = Brushes.Transparent;
                ThemeResources.SetDynamic(entry.IconHost, Border.BackgroundProperty, "Surface");
                ThemeResources.SetDynamic(entry.IconHost, Border.BorderBrushProperty, "Border");
                ThemeResources.SetDynamic(entry.Icon, AvaloniaShape.StrokeProperty, "InkSecondary");
                ThemeResources.SetDynamic(entry.Label, TextBlock.ForegroundProperty, "InkSecondary");
            }
        }
    }

    private StackPanel BuildAppearancePage()
    {
        var page = new StackPanel();
        page.Children.Add(PageHeader("APPEARANCE", "L.Appearance", "L.SettingsAppearanceDesc"));
        page.Children.Add(SettingCard(
            SegmentSettingRow(
                "L.Theme",
                "L.SettingsThemeDesc",
                ("L.ThemeLight", () => _services.SetTheme(ThemeService.LightMode), () => _services.Theme.Mode == ThemeService.LightMode),
                ("L.ThemeDark", () => _services.SetTheme(ThemeService.DarkMode), () => _services.Theme.Mode == ThemeService.DarkMode)),
            SegmentSettingRow(
                "L.SettingsInterfaceLanguage",
                "L.SettingsInterfaceLanguageDesc",
                ("中文", () => _services.SetLanguage(LocalizationService.ChineseSimplified), () => _services.Localization.Language == LocalizationService.ChineseSimplified),
                ("English", () => _services.SetLanguage(LocalizationService.English), () => _services.Localization.Language == LocalizationService.English)),
            SwitchSettingRow("L.HighContrast", "L.SettingsHighContrastDesc", () => _services.Settings.HighContrast, value => _services.SetHighContrast(value)),
            SwitchSettingRow("L.ReduceMotion", "L.SettingsReduceMotionDesc", () => _services.Settings.ReduceMotion, value => _services.Settings.ReduceMotion = value)));

        page.Children.Add(SectionCaption("L.SettingsShortcutsCaption"));

        var shortcutCopy = CopyBlock("L.SettingsCustomShortcuts", "L.SettingsCustomShortcutDesc");
        var shortcutsButton = new Button
        {
            Content = ButtonWithIcon("IconKeyboard", "L.EditShortcuts", "Coral"),
            Height = 33,
            Padding = new Thickness(12, 0),
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Background = ThemeResources.Brush("Surface", Color.Parse("#FFFFFF")),
            VerticalAlignment = VerticalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(shortcutsButton, Border.BorderBrushProperty, "Border");
        shortcutsButton.Click += (_, _) => _ = ShortcutsWindow.ShowAsync(this, _services);
        page.Children.Add(SettingCard(Row(shortcutCopy, shortcutsButton)));

        var applyCopy = CopyBlock("L.SettingsApplyNowTitle", "L.SettingsApplyNowDesc");
        page.Children.Add(PreviewNote(applyCopy, "IconRefresh"));
        return page;
    }

    private StackPanel BuildEditorPage()
    {
        var page = new StackPanel();
        page.Children.Add(PageHeader("EDITOR", "L.Editor", "L.SettingsEditorDesc"));

        var sizeField = CreateStepper(_fontSize, _fontSize.Minimum, _fontSize.Maximum, 1);
        var lineField = CreateStepper(_lineHeight, _lineHeight.Minimum, _lineHeight.Maximum, 0.05m);
        page.Children.Add(SettingCard(
            Row(CopyBlock("L.FontSize", "L.SettingsFontSizeDesc"), sizeField),
            Row(CopyBlock("L.EditorLineHeight", "L.SettingsLineHeightDesc"), lineField)));

        _previewText = new TextBlock
        {
            Text = SampleText(),
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            Foreground = ThemeResources.Brush("Ink", Color.Parse(InkFallback)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 4, 0, 0)
        };
        ThemeResources.SetDynamic(_previewText, TextBlock.ForegroundProperty, "Ink");
        var previewCopy = new StackPanel { Spacing = 0 };
        var previewTitle = Text("L.SettingsLivePreview");
        previewTitle.FontSize = 11.5;
        previewTitle.FontWeight = FontWeight.SemiBold;
        previewCopy.Children.Add(previewTitle);
        previewCopy.Children.Add(_previewText);
        page.Children.Add(PreviewNote(previewCopy, null, "Aa"));

        page.Children.Add(SectionCaption("L.SettingsEditorOptionsCaption"));
        page.Children.Add(SettingCard(
            SwitchSettingRow("L.LineNumbers", "L.SettingsLineNumbersDesc", () => _services.Settings.ShowLineNumbers, value => _services.Settings.ShowLineNumbers = value),
            SwitchSettingRow("L.WordWrap", "L.SettingsWordWrapDesc", () => _services.Settings.WordWrap, value => _services.Settings.WordWrap = value),
            SwitchSettingRow("L.WrapCodeBlocks", "L.SettingsWrapCodeBlocksDesc", () => _services.Settings.WrapCodeBlocks, value => _services.Settings.WrapCodeBlocks = value),
            SwitchSettingRow("L.ContextToolbar", "L.SettingsContextToolbarDesc", () => _services.Settings.ShowContextToolbar, value => _services.Settings.ShowContextToolbar = value),
            SwitchSettingRow("L.TypewriterScroll", "L.SettingsTypewriterDesc", () => _services.Settings.TypewriterScroll, value => _services.Settings.TypewriterScroll = value),
            SwitchSettingRow("L.ReadingProgress", "L.SettingsReadingProgressDesc", () => _services.Settings.ShowReadingProgress, value => _services.Settings.ShowReadingProgress = value)));
        return page;
    }

    private StackPanel BuildBehaviorPage()
    {
        var page = new StackPanel();
        page.Children.Add(PageHeader("BEHAVIOR", "L.Behavior", "L.SettingsBehaviorDesc"));
        page.Children.Add(SettingCard(
            SwitchSettingRow("L.AutoSave", "L.SettingsAutoSaveDesc", () => _services.Settings.AutoSave, value => _services.Settings.AutoSave = value),
            SwitchSettingRow("L.RestoreSession", "L.SettingsRestoreSessionDesc", () => _services.Settings.RestoreLastFile, value => _services.Settings.RestoreLastFile = value),
            SwitchSettingRow("L.EmbedExportImages", "L.SettingsEmbedImagesDesc", () => _services.Settings.EmbedExportImages, value => _services.Settings.EmbedExportImages = value)));

        var draftCopy = CopyBlock("L.SettingsDraftTitle", "L.DraftNote");
        page.Children.Add(PreviewNote(draftCopy, "IconSave"));
        return page;
    }

    private StackPanel PageHeader(string kickerText, string titleKey, string descriptionKey)
    {
        var header = new StackPanel { Margin = new Thickness(0, 0, 0, 18) };
        var kicker = new TextBlock
        {
            Text = kickerText,
            FontSize = 10,
            FontWeight = FontWeight.Bold,
            LetterSpacing = 1.5,
            Margin = new Thickness(0, 0, 0, 6)
        };
        ThemeResources.SetDynamic(kicker, TextBlock.ForegroundProperty, "Coral");
        header.Children.Add(kicker);
        var title = Text(titleKey);
        title.FontSize = 25;
        title.FontWeight = FontWeight.SemiBold;
        title.LetterSpacing = -0.4;
        header.Children.Add(title);
        var desc = Text(descriptionKey);
        desc.FontSize = 12.5;
        desc.Margin = new Thickness(0, 5, 0, 0);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.LineHeight = 19.4;
        ThemeResources.SetDynamic(desc, TextBlock.ForegroundProperty, "InkSecondary");
        header.Children.Add(desc);
        return header;
    }

    private TextBlock SectionCaption(string key, Thickness? margin = null)
    {
        var text = Text(key);
        text.FontSize = 10;
        text.FontWeight = FontWeight.Bold;
        text.LetterSpacing = 1.4;
        text.Margin = margin ?? new Thickness(4, 18, 4, 8);
        ThemeResources.SetDynamic(text, TextBlock.ForegroundProperty, "InkTertiary");
        return text;
    }

    private Border BuildFooter()
    {
        var footer = new Border { Padding = new Thickness(0, 18, 0, 20) };
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var hint = Text("L.SettingsAllSaved");
        hint.FontSize = 10.5;
        hint.VerticalAlignment = VerticalAlignment.Center;
        ThemeResources.SetDynamic(hint, TextBlock.ForegroundProperty, "InkTertiary");
        grid.Children.Add(hint);
        var done = new Button
        {
            Content = Text("L.CloseSettings"),
            Height = 38,
            MinWidth = 104,
            Padding = new Thickness(16, 0),
            CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(0),
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(done, Button.BackgroundProperty, "Coral");
        ThemeResources.SetDynamic(done, Button.ForegroundProperty, "OnCoral");
        done.Click += (_, _) => Close();
        Grid.SetColumn(done, 1);
        grid.Children.Add(done);
        footer.Child = grid;
        return footer;
    }

    private Border SettingCard(params Control[] rows)
    {
        var panel = new StackPanel { Spacing = 0 };
        for (var index = 0; index < rows.Length; index++)
        {
            panel.Children.Add(rows[index]);
            if (index == rows.Length - 1 && rows[index] is Border last)
            {
                last.BorderThickness = new Thickness(0);
            }
        }

        var card = new Border
        {
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(16, 6, 16, 6),
            Child = panel,
            BoxShadow = BoxShadows.Parse("0 8 24 0 #0B3261AC")
        };
        ThemeResources.SetDynamic(card, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(card, Border.BorderBrushProperty, "Border");
        return card;
    }

    private Border Row(Control copy, Control control)
    {
        var row = new Border
        {
            MinHeight = 61,
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        ThemeResources.SetDynamic(row, Border.BorderBrushProperty, "Border");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            ColumnSpacing = 18
        };
        grid.Children.Add(copy);
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        row.Child = grid;
        return row;
    }

    private Border SwitchSettingRow(string labelKey, string descriptionKey, Func<bool> getter, Action<bool> setter)
    {
        var toggle = CreateSwitch(labelKey, getter, setter);
        return Row(CopyBlock(labelKey, descriptionKey), toggle);
    }

    private Border SegmentSettingRow(
        string labelKey,
        string descriptionKey,
        params (string LabelKey, Action Select, Func<bool> IsSelected)[] options)
    {
        var control = BuildSegment(options);
        return Row(CopyBlock(labelKey, descriptionKey), control);
    }

    private StackPanel CopyBlock(string titleKey, string descriptionKey)
    {
        var copy = new StackPanel { Spacing = 0, VerticalAlignment = VerticalAlignment.Center };
        var title = Text(titleKey);
        title.FontSize = 13;
        title.FontWeight = FontWeight.SemiBold;
        var desc = Text(descriptionKey);
        desc.FontSize = 10.5;
        desc.Margin = new Thickness(0, 3, 0, 0);
        desc.TextWrapping = TextWrapping.Wrap;
        desc.LineHeight = 14.2;
        ThemeResources.SetDynamic(desc, TextBlock.ForegroundProperty, "InkTertiary");
        copy.Children.Add(title);
        copy.Children.Add(desc);
        return copy;
    }

    private Border BuildSegment(
        (string LabelKey, Action Select, Func<bool> IsSelected)[] options)
    {
        var host = new Border
        {
            CornerRadius = new CornerRadius(11),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(3),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(host, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(host, Border.BorderBrushProperty, "Border");
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var parts = new List<(Button Button, TextBlock Text, Func<bool> Active)>();
        foreach (var option in options)
        {
            var optionText = Text(option.LabelKey);
            optionText.FontSize = 12;
            var button = new Button
            {
                Content = optionText,
                MinWidth = 65,
                Height = 28,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(8),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Click += (_, _) =>
            {
                option.Select();
                RefreshStates();
            };
            LocalizationService.Bind(button, AutomationProperties.NameProperty, option.LabelKey);
            parts.Add((button, optionText, option.IsSelected));
            stack.Children.Add(button);
        }

        host.Child = stack;
        _refreshActions.Add(() =>
        {
            foreach (var (button, text, active) in parts)
            {
                var isActive = active();
                if (isActive)
                {
                    ThemeResources.SetDynamic(button, Button.BackgroundProperty, "Coral");
                    ThemeResources.SetDynamic(text, TextBlock.ForegroundProperty, "OnCoral");
                }
                else
                {
                    button.Background = Brushes.Transparent;
                    ThemeResources.SetDynamic(text, TextBlock.ForegroundProperty, "InkSecondary");
                }
            }
        });
        return host;
    }

    private Border CreateSwitch(string labelKey, Func<bool> getter, Action<bool> setter)
    {
        var knob = new Border
        {
            Width = 16,
            Height = 16,
            CornerRadius = new CornerRadius(8),
            Background = Brushes.White,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            BoxShadow = BoxShadows.Parse("0 1 4 0 #3817263B")
        };
        var track = new Border
        {
            Width = 38,
            Height = 22,
            Padding = new Thickness(3),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(11),
            Child = knob,
            Focusable = true,
            Cursor = new Cursor(StandardCursorType.Hand)
        };
        track.Classes.Add("settingsSwitch");
        LocalizationService.Bind(track, AutomationProperties.NameProperty, labelKey);
        track.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(track).Properties.IsLeftButtonPressed)
            {
                return;
            }

            setter(!getter());
            _services.SaveSettings();
            ApplySwitchVisual(track, knob, getter());
            e.Handled = true;
        };
        track.KeyDown += (_, e) =>
        {
            if (e.Key is Key.Space or Key.Enter)
            {
                setter(!getter());
                _services.SaveSettings();
                ApplySwitchVisual(track, knob, getter());
                e.Handled = true;
            }
        };
        ApplySwitchVisual(track, knob, getter());
        _refreshActions.Add(() => ApplySwitchVisual(track, knob, getter()));
        return track;
    }

    private static void ApplySwitchVisual(Border track, Border knob, bool on)
    {
        knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        ThemeResources.SetDynamic(track, Border.BackgroundProperty, on ? "Coral" : "BorderStrong");
    }

    private Border CreateStepper(NumericUpDown number, decimal minimum, decimal maximum, decimal step)
    {
        var minus = StepperButton(plus: false);
        var plus = StepperButton(plus: true);
        minus.Click += (_, _) => SetStepperValue(number, (number.Value ?? minimum) - step, minimum, maximum);
        plus.Click += (_, _) => SetStepperValue(number, (number.Value ?? minimum) + step, minimum, maximum);

        var leftLine = new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Right };
        var rightLine = new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Left };
        ThemeResources.SetDynamic(leftLine, Border.BackgroundProperty, "Border");
        ThemeResources.SetDynamic(rightLine, Border.BackgroundProperty, "Border");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("36,*,36")
        };
        grid.Children.Add(minus);
        grid.Children.Add(leftLine);
        Grid.SetColumn(number, 1);
        grid.Children.Add(number);
        Grid.SetColumn(rightLine, 1);
        grid.Children.Add(rightLine);
        Grid.SetColumn(plus, 2);
        grid.Children.Add(plus);

        var host = new Border
        {
            Width = 150,
            Height = 38,
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Child = grid,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(host, Border.BackgroundProperty, "SurfaceAlt");
        ThemeResources.SetDynamic(host, Border.BorderBrushProperty, "Border");
        return host;
    }

    private Button StepperButton(bool plus)
    {
        var glyph = new Grid
        {
            Width = 36,
            Height = 36,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var horizontal = new Border
        {
            Width = 10,
            Height = 1.5,
            CornerRadius = new CornerRadius(0.75),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(horizontal, Border.BackgroundProperty, "InkSecondary");
        glyph.Children.Add(horizontal);
        if (plus)
        {
            var vertical = new Border
            {
                Width = 1.5,
                Height = 10,
                CornerRadius = new CornerRadius(0.75),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ThemeResources.SetDynamic(vertical, Border.BackgroundProperty, "InkSecondary");
            glyph.Children.Add(vertical);
        }

        var button = new Button
        {
            Content = glyph,
            Width = 36,
            Height = 36,
            Padding = new Thickness(0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        return button;
    }

    private static void SetStepperValue(NumericUpDown number, decimal value, decimal minimum, decimal maximum)
    {
        var clamped = Math.Clamp(value, minimum, maximum);
        number.Value = Math.Round(clamped, 2, MidpointRounding.AwayFromZero);
    }

    private Border PreviewNote(Control content, string? iconKey, string? glyphText = null)
    {
        var note = new Border
        {
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 13),
            Margin = new Thickness(0, 16, 0, 0)
        };
        ThemeResources.SetDynamic(note, Border.BackgroundProperty, "SurfaceAlt");
        ThemeResources.SetDynamic(note, Border.BorderBrushProperty, "Border");

        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*"),
            ColumnSpacing = 11
        };
        var mark = new Border
        {
            Width = 27,
            Height = 27,
            CornerRadius = new CornerRadius(8),
            VerticalAlignment = VerticalAlignment.Top
        };
        ThemeResources.SetDynamic(mark, Border.BackgroundProperty, "CoralSoft");
        if (glyphText is not null)
        {
            var glyph = new TextBlock
            {
                Text = glyphText,
                FontSize = 12,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            ThemeResources.SetDynamic(glyph, TextBlock.ForegroundProperty, "Coral");
            mark.Child = glyph;
        }
        else if (iconKey is not null)
        {
            mark.Child = Glyph(iconKey, 14, "Coral");
        }

        grid.Children.Add(mark);
        Grid.SetColumn(content, 1);
        grid.Children.Add(content);
        note.Child = grid;
        return note;
    }

    private Control ButtonWithIcon(string iconKey, string labelKey, string iconBrushKey)
    {
        var stack = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 7,
            VerticalAlignment = VerticalAlignment.Center
        };
        stack.Children.Add(Glyph(iconKey, 14, iconBrushKey));
        var label = Text(labelKey);
        label.FontSize = 12;
        label.FontWeight = FontWeight.SemiBold;
        label.VerticalAlignment = VerticalAlignment.Center;
        stack.Children.Add(label);
        return stack;
    }

    private void RefreshStates()
    {
        foreach (var refresh in _refreshActions.ToArray())
        {
            refresh();
        }
    }

    private void UpdateSample()
    {
        if (_previewText is null)
        {
            return;
        }

        _previewText.FontSize = _services.Settings.EditorFontSize;
        _previewText.LineHeight = _services.Settings.EditorFontSize * _services.Settings.EditorLineHeight;
    }

    private string SampleText() => _services.Localization.Language == LocalizationService.ChineseSimplified
        ? "把复杂的事情写清楚。\n第二行用来观察行高。"
        : "Make the complicated clear.\nA second line shows the line height.";

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }

    private static AvaloniaPath Glyph(string key, double size, string brushKey)
    {
        var path = new AvaloniaPath
        {
            Data = ThemeResources.Geometry(key),
            StrokeThickness = 1.8,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Width = size,
            Height = size,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        ThemeResources.SetDynamic(path, AvaloniaShape.StrokeProperty, brushKey);
        return path;
    }
}
