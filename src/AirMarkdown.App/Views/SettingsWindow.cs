using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

/// <summary>
/// The settings that matter in 0.1. Everything applies immediately and is written to
/// disk on change; there is no separate save step to forget.
/// </summary>
public sealed class SettingsWindow : Window
{
    private readonly AppServices _services;
    private readonly RadioButton _lightTheme;
    private readonly RadioButton _darkTheme;
    private readonly RadioButton _chinese;
    private readonly RadioButton _english;
    private readonly NumericUpDown _fontSize;
    private readonly CheckBox _lineNumbers;
    private readonly CheckBox _wordWrap;
    private readonly CheckBox _embedExportImages;
    private readonly CheckBox _restoreLastFile;

    internal SettingsWindow(AppServices services)
    {
        _services = services;
        Title = services.Localization.T("L.SettingsTitle");
        Width = 540;
        Height = 520;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeResources.SetDynamic(this, BackgroundProperty, "Paper");

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(24)
        };

        var header = new TextBlock { FontSize = 19, FontWeight = FontWeight.SemiBold };
        LocalizationService.BindText(header, "L.SettingsTitle");
        root.Children.Add(header);

        var content = new StackPanel { Spacing = 0, Margin = new Thickness(0, 18, 0, 0) };

        content.Children.Add(SectionLabel("L.Appearance"));
        var themeRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 8, 0, 0) };
        _lightTheme = ThemeRadio("L.ThemeLight", ThemeService.LightMode);
        _darkTheme = ThemeRadio("L.ThemeDark", ThemeService.DarkMode);
        themeRow.Children.Add(_lightTheme);
        themeRow.Children.Add(_darkTheme);
        content.Children.Add(themeRow);

        var languageRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 12, 0, 0) };
        _chinese = new RadioButton { GroupName = "language", Content = new TextBlock { Text = "中文" } };
        _english = new RadioButton { GroupName = "language", Content = new TextBlock { Text = "English" } };
        _chinese.Click += (_, _) => services.SetLanguage(LocalizationService.ChineseSimplified);
        _english.Click += (_, _) => services.SetLanguage(LocalizationService.English);
        languageRow.Children.Add(_chinese);
        languageRow.Children.Add(_english);
        content.Children.Add(languageRow);

        content.Children.Add(SectionLabel("L.Editor", topMargin: 22));

        var fontSizeRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 12,
            Margin = new Thickness(0, 8, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var fontSizeLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
        LocalizationService.BindText(fontSizeLabel, "L.FontSize");
        fontSizeRow.Children.Add(fontSizeLabel);
        _fontSize = new NumericUpDown
        {
            Minimum = 9,
            Maximum = 24,
            Increment = 1,
            Value = (decimal)services.Settings.EditorFontSize,
            Width = 110,
            FormatString = "0"
        };
        _fontSize.ValueChanged += (_, _) =>
        {
            if (_fontSize.Value is { } value)
            {
                services.Settings.EditorFontSize = Math.Clamp((double)value, 9, 24);
                services.SaveSettings();
            }
        };
        fontSizeRow.Children.Add(_fontSize);
        content.Children.Add(fontSizeRow);

        _lineNumbers = Check("L.LineNumbers");
        _lineNumbers.IsChecked = services.Settings.ShowLineNumbers;
        _lineNumbers.Click += (_, _) =>
        {
            services.Settings.ShowLineNumbers = _lineNumbers.IsChecked == true;
            services.SaveSettings();
        };
        content.Children.Add(_lineNumbers);

        _wordWrap = Check("L.WordWrap");
        _wordWrap.IsChecked = services.Settings.WordWrap;
        _wordWrap.Click += (_, _) =>
        {
            services.Settings.WordWrap = _wordWrap.IsChecked == true;
            services.SaveSettings();
        };
        content.Children.Add(_wordWrap);

        _embedExportImages = Check("L.EmbedExportImages");
        _embedExportImages.IsChecked = services.Settings.EmbedExportImages;
        _embedExportImages.Click += (_, _) =>
        {
            services.Settings.EmbedExportImages = _embedExportImages.IsChecked == true;
            services.SaveSettings();
        };
        content.Children.Add(_embedExportImages);

        content.Children.Add(SectionLabel("L.Behavior", topMargin: 22));
        _restoreLastFile = Check("L.RestoreLastFile");
        _restoreLastFile.IsChecked = services.Settings.RestoreLastFile;
        _restoreLastFile.Click += (_, _) =>
        {
            services.Settings.RestoreLastFile = _restoreLastFile.IsChecked == true;
            services.SaveSettings();
        };
        content.Children.Add(_restoreLastFile);

        var note = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 18, 0, 0)
        };
        LocalizationService.BindText(note, "L.DraftNote");
        content.Children.Add(note);

        var scroll = new ScrollViewer { Content = content };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var done = new Button { Content = Text("L.CloseSettings"), MinWidth = 100, HorizontalAlignment = HorizontalAlignment.Right };
        done.Classes.Add("primary");
        done.Click += (_, _) => Close();
        Grid.SetRow(done, 2);
        root.Children.Add(done);

        Content = root;
        UpdateChecks();
        services.Localization.LanguageChanged += OnLanguageChanged;
        Opened += (_, _) => done.Focus();
        Closed += (_, _) => services.Localization.LanguageChanged -= OnLanguageChanged;
    }

    public static Task ShowAsync(Window owner, AppServices services)
    {
        var dialog = new SettingsWindow(services);
        return dialog.ShowDialog(owner);
    }

    private void UpdateChecks()
    {
        _lightTheme.IsChecked = _services.Theme.Mode == ThemeService.LightMode;
        _darkTheme.IsChecked = _services.Theme.Mode == ThemeService.DarkMode;
        _chinese.IsChecked = _services.Localization.Language == LocalizationService.ChineseSimplified;
        _english.IsChecked = _services.Localization.Language == LocalizationService.English;
    }

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        Title = _services.Localization.T("L.SettingsTitle");
        UpdateChecks();
    }

    private RadioButton ThemeRadio(string key, string mode)
    {
        var radio = new RadioButton
        {
            GroupName = "theme",
            Content = Text(key)
        };
        radio.Click += (_, _) =>
        {
            _services.SetTheme(mode);
            UpdateChecks();
        };
        return radio;
    }

    private CheckBox Check(string key) => new()
    {
        Content = Text(key),
        Margin = new Thickness(0, 10, 0, 0),
        FontSize = 13
    };

    private static TextBlock SectionLabel(string key, double topMargin = 0)
    {
        var text = Text(key);
        text.Classes.Add("sectionLabel");
        text.Margin = new Thickness(0, topMargin, 0, 0);
        return text;
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
