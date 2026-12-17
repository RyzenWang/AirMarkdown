using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

/// <summary>
/// Grouped, card-based settings. Every change applies immediately; there is no Save button.
/// </summary>
public sealed class SettingsWindow : Window
{
    private readonly AppServices _services;
    private readonly List<Action> _refreshActions = [];
    private readonly TextBlock _previewText;

    internal SettingsWindow(AppServices services)
    {
        _services = services;
        Title = services.Localization.T("L.SettingsTitle");
        Width = 620;
        Height = 680;
        MinWidth = 520;
        MinHeight = 520;
        CanResize = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeResources.SetDynamic(this, BackgroundProperty, "Paper");

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(24)
        };

        var header = new StackPanel { Spacing = 4 };
        header.Children.Add(new TextBlock
        {
            Text = services.Localization.T("L.SettingsTitle"),
            FontSize = 22,
            FontWeight = FontWeight.SemiBold
        });
        header.Children.Add(new TextBlock
        {
            Text = services.Localization.T("L.SettingsNote"),
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"))
        });
        root.Children.Add(header);

        var content = new StackPanel { Spacing = 12, Margin = new Thickness(0, 16, 0, 0) };

        var appearance = new StackPanel { Spacing = 10 };
        appearance.Children.Add(SectionLabel("L.Appearance"));
        appearance.Children.Add(SegmentRow(
            "L.Theme",
            ("L.ThemeLight", () => services.SetTheme(ThemeService.LightMode), () => services.Theme.Mode == ThemeService.LightMode),
            ("L.ThemeDark", () => services.SetTheme(ThemeService.DarkMode), () => services.Theme.Mode == ThemeService.DarkMode)));
        appearance.Children.Add(SegmentRow(
            "L.Language",
            ("中文", () => services.SetLanguage(LocalizationService.ChineseSimplified), () => services.Localization.Language == LocalizationService.ChineseSimplified),
            ("English", () => services.SetLanguage(LocalizationService.English), () => services.Localization.Language == LocalizationService.English)));
        appearance.Children.Add(CheckRow("L.HighContrast", () => services.Settings.HighContrast, value => services.SetHighContrast(value)));
        appearance.Children.Add(CheckRow("L.ReduceMotion", () => services.Settings.ReduceMotion, value => services.Settings.ReduceMotion = value));
        var shortcutsRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(0, 2)
        };
        var shortcutsLabel = Text("L.Shortcuts");
        shortcutsLabel.FontSize = 12.5;
        shortcutsLabel.VerticalAlignment = VerticalAlignment.Center;
        shortcutsRow.Children.Add(shortcutsLabel);
        var shortcutsButton = new Button
        {
            Content = Text("L.EditShortcuts"),
            Height = 30,
            Padding = new Thickness(10, 0)
        };
        shortcutsButton.Classes.Add("ghost");
        shortcutsButton.Click += (_, _) => _ = ShortcutsWindow.ShowAsync(this, services);
        Grid.SetColumn(shortcutsButton, 1);
        shortcutsRow.Children.Add(shortcutsButton);
        appearance.Children.Add(shortcutsRow);
        content.Children.Add(Card(appearance));

        var editor = new StackPanel { Spacing = 8 };
        editor.Children.Add(SectionLabel("L.Editor"));

        var numericRow = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*"),
            ColumnSpacing = 12
        };
        var fontSizeLabel = Text("L.FontSize");
        fontSizeLabel.VerticalAlignment = VerticalAlignment.Center;
        numericRow.Children.Add(fontSizeLabel);
        var fontSize = new NumericUpDown
        {
            Minimum = 9,
            Maximum = 36,
            Increment = 1,
            Value = (decimal)services.Settings.EditorFontSize,
            Width = 110,
            FormatString = "0"
        };
        Grid.SetColumn(fontSize, 1);
        numericRow.Children.Add(fontSize);

        var lineHeightLabel = Text("L.EditorLineHeight");
        lineHeightLabel.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(lineHeightLabel, 2);
        numericRow.Children.Add(lineHeightLabel);
        var lineHeight = new NumericUpDown
        {
            Minimum = 1.2m,
            Maximum = 2.0m,
            Increment = 0.05m,
            Value = (decimal)services.Settings.EditorLineHeight,
            Width = 110,
            FormatString = "0.00"
        };
        Grid.SetColumn(lineHeight, 3);
        numericRow.Children.Add(lineHeight);
        editor.Children.Add(numericRow);

        _previewText = new TextBlock
        {
            Text = services.Localization.Language == LocalizationService.ChineseSimplified
                ? "示例：把复杂的事情写清楚。\n第二行用来观察行高。"
                : "Sample: make the complicated clear.\nA second line shows the line height.",
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            Foreground = ThemeResources.Brush("Ink", Color.Parse("#17263B")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(10, 0, 10, 8)
        };
        var previewBox = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(6),
            Child = _previewText
        };
        ThemeResources.SetDynamic(previewBox, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(previewBox, Border.BorderBrushProperty, "Border");
        previewBox.BorderThickness = new Thickness(1);
        editor.Children.Add(previewBox);

        fontSize.ValueChanged += (_, _) =>
        {
            if (fontSize.Value is { } value)
            {
                services.Settings.EditorFontSize = Math.Clamp((double)value, 9, 36);
                UpdateSample();
                services.SaveSettings();
            }
        };
        lineHeight.ValueChanged += (_, _) =>
        {
            if (lineHeight.Value is { } value)
            {
                services.Settings.EditorLineHeight = Math.Clamp((double)value, 1.2, 2.0);
                UpdateSample();
                services.SaveSettings();
            }
        };
        UpdateSample();

        editor.Children.Add(CheckRow("L.LineNumbers", () => services.Settings.ShowLineNumbers, value => services.Settings.ShowLineNumbers = value));
        editor.Children.Add(CheckRow("L.WordWrap", () => services.Settings.WordWrap, value => services.Settings.WordWrap = value));
        editor.Children.Add(CheckRow("L.ContextToolbar", () => services.Settings.ShowContextToolbar, value => services.Settings.ShowContextToolbar = value));
        editor.Children.Add(CheckRow("L.TypewriterScroll", () => services.Settings.TypewriterScroll, value => services.Settings.TypewriterScroll = value));
        editor.Children.Add(CheckRow("L.ReadingProgress", () => services.Settings.ShowReadingProgress, value => services.Settings.ShowReadingProgress = value));
        content.Children.Add(Card(editor));

        var behavior = new StackPanel { Spacing = 4 };
        behavior.Children.Add(SectionLabel("L.Behavior"));
        behavior.Children.Add(CheckRow("L.AutoSave", () => services.Settings.AutoSave, value => services.Settings.AutoSave = value));
        behavior.Children.Add(CheckRow("L.RestoreSession", () => services.Settings.RestoreLastFile, value => services.Settings.RestoreLastFile = value));
        behavior.Children.Add(CheckRow("L.EmbedExportImages", () => services.Settings.EmbedExportImages, value => services.Settings.EmbedExportImages = value));
        var note = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 11.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            Margin = new Thickness(0, 6, 0, 0)
        };
        LocalizationService.BindText(note, "L.DraftNote");
        behavior.Children.Add(note);
        content.Children.Add(Card(behavior));

        var scroll = new ScrollViewer
        {
            Content = content,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 0, -8, 0)
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        var close = new Button
        {
            Content = Text("L.CloseSettings"),
            MinWidth = 100,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        close.Classes.Add("primary");
        close.Click += (_, _) => Close();
        Grid.SetColumn(close, 1);
        footer.Children.Add(close);
        Grid.SetRow(footer, 2);
        footer.Margin = new Thickness(0, 14, 0, 0);
        root.Children.Add(footer);

        Content = root;

        services.Localization.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => services.Localization.LanguageChanged -= OnLanguageChanged;
        Opened += (_, _) => close.Focus();
        RefreshStates();
    }

    public static Task ShowAsync(Window owner, AppServices services)
    {
        var dialog = new SettingsWindow(services);
        return dialog.ShowDialog(owner);
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Title = _services.Localization.T("L.SettingsTitle");
        _previewText.Text = SampleText();
        RefreshStates();
    }

    private void RefreshStates()
    {
        foreach (var refresh in _refreshActions)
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
        ? "示例：把复杂的事情写清楚。\n第二行用来观察行高。"
        : "Sample: make the complicated clear.\nA second line shows the line height.";

    private Border Card(Control child)
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(12),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(14, 12),
            Child = child
        };
        ThemeResources.SetDynamic(border, Border.BackgroundProperty, "SurfaceAlt");
        ThemeResources.SetDynamic(border, Border.BorderBrushProperty, "Border");
        return border;
    }

    private static TextBlock SectionLabel(string key)
    {
        var text = Text(key);
        text.Classes.Add("sectionLabel");
        return text;
    }

    private Control CheckRow(string key, Func<bool> getter, Action<bool> setter)
    {
        var check = new CheckBox
        {
            Content = Text(key),
            IsChecked = getter(),
            Margin = new Thickness(0, 2)
        };
        check.Click += (_, _) =>
        {
            setter(check.IsChecked == true);
            _services.SaveSettings();
        };
        return check;
    }

    private Control SegmentRow(string labelKey, params (string LabelKey, Action Select, Func<bool> IsSelected)[] options)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("128,*")
        };
        var label = Text(labelKey);
        label.FontSize = 12.5;
        label.VerticalAlignment = VerticalAlignment.Center;
        grid.Children.Add(label);

        var host = new Border
        {
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(2),
            HorizontalAlignment = HorizontalAlignment.Right
        };
        ThemeResources.SetDynamic(host, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(host, Border.BorderBrushProperty, "Border");
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 1 };
        var parts = new List<(Button Button, TextBlock Text, Func<bool> Active)>();
        foreach (var option in options)
        {
            var optionText = Text(option.LabelKey);
            var button = new Button
            {
                Content = optionText,
                Height = 28,
                Padding = new Thickness(11, 0),
                MinWidth = 62,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(7),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Click += (_, _) =>
            {
                option.Select();
                RefreshStates();
            };
            parts.Add((button, optionText, option.IsSelected));
            stack.Children.Add(button);
        }

        host.Child = stack;
        Grid.SetColumn(host, 1);
        grid.Children.Add(host);
        _refreshActions.Add(() =>
        {
            foreach (var (button, text, active) in parts)
            {
                if (active())
                {
                    button.Classes.Add("tabButton");
                    if (!button.Classes.Contains("active"))
                    {
                        button.Classes.Add("active");
                    }
                }
                else
                {
                    button.Classes.Remove("active");
                }

                ThemeResources.SetDynamic(text, TextBlock.ForegroundProperty, active() ? "Ink" : "InkSecondary");
            }
        });
        return grid;
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
