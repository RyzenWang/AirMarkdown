using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private Popup? _openMenu;

    private sealed record MenuEntry(string Label, Action Action, string? Shortcut = null);

    private void ShowMenu(Control anchor, IReadOnlyList<MenuEntry> entries)
    {
        _openMenu?.Close();
        var panel = new StackPanel { Spacing = 2, MinWidth = 230, MaxWidth = 360 };
        Popup? popup = null;

        foreach (var entry in entries)
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            row.Children.Add(new TextBlock
            {
                Text = entry.Label,
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            if (!string.IsNullOrEmpty(entry.Shortcut))
            {
                var shortcut = new TextBlock
                {
                    Text = entry.Shortcut,
                    FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                    FontSize = 10,
                    Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
                    Margin = new Thickness(18, 0, 2, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(shortcut, 1);
                row.Children.Add(shortcut);
            }

            var button = new Button
            {
                Content = row,
                Height = 32,
                Padding = new Thickness(9, 0),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            button.Classes.Add("menuItem");
            var captured = entry;
            button.Click += (_, _) =>
            {
                popup?.Close();
                captured.Action();
            };
            panel.Children.Add(button);
        }

        var border = new Border
        {
            Child = panel,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(5),
            MinWidth = 230
        };
        ThemeResources.SetDynamic(border, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(border, Border.BorderBrushProperty, "BorderStrong");

        popup = new Popup
        {
            Child = border,
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            HorizontalOffset = 0,
            VerticalOffset = 4,
            IsLightDismissEnabled = true
        };
        var current = popup;
        popup.Closed += (_, _) =>
        {
            if (ReferenceEquals(_openMenu, current))
            {
                _openMenu = null;
            }
        };
        _openMenu = popup;
        popup.Open();
    }

    private void ShowHeadingMenu(Button anchor)
    {
        var localization = _services.Localization;
        var entries = new List<MenuEntry>
        {
            new(localization.T("L.Paragraph"), ClearHeading, "Ctrl+0"),
            new(localization.T("L.Heading1"), () => ApplyHeading(1), "Ctrl+1"),
            new(localization.T("L.Heading2"), () => ApplyHeading(2), "Ctrl+2"),
            new(localization.T("L.Heading3"), () => ApplyHeading(3), "Ctrl+3"),
            new(localization.T("L.Heading4"), () => ApplyHeading(4), "Ctrl+4"),
            new(localization.T("L.Heading5"), () => ApplyHeading(5), "Ctrl+5"),
            new(localization.T("L.Heading6"), () => ApplyHeading(6), "Ctrl+6")
        };
        ShowMenu(anchor, entries);
    }

    private void ShowInsertMenu(Button anchor)
    {
        var localization = _services.Localization;
        var entries = new List<MenuEntry>
        {
            new(localization.T("L.FormatTable"), InsertTable),
            new(localization.T("L.FormatImage"), () => _ = PickAndInsertImageAsync()),
            new(localization.T("L.InsertCodeBlock"), InsertCodeBlock),
            new(localization.T("L.FormatRule"), InsertHorizontalRule),
            new(localization.T("L.ShortcutToc"), InsertTableOfContents)
        };
        ShowMenu(anchor, entries);
    }

    private void ShowMoreMenu()
    {
        if (_moreButton is null)
        {
            return;
        }

        var localization = _services.Localization;
        var entries = new List<MenuEntry>
        {
            new(localization.T("L.Language"), ToggleLanguage, ShortcutHintOrNull("toggleLanguage")),
            new(localization.T("L.Print"), () => _ = PrintAsync(), ShortcutHintOrNull("print")),
            new(localization.T("L.OpenParentFolder"), () => _ = OpenParentFolderAsync(), ShortcutHintOrNull("openParentFolder")),
            new(localization.T("L.NewFolder"), () => _ = NewFolderAsync()),
            new(localization.T("L.LocalHistory"), ShowLocalHistory, ShortcutHintOrNull("localHistory")),
            new(localization.T("L.Settings"), () => _ = SettingsWindow.ShowAsync(this, _services)),
            new(localization.T("L.Shortcuts"), () => _ = HelpWindow.ShowAsync(this, _services), ShortcutHintOrNull("toggleHelp")),
            new(localization.T("L.About"), () => _ = AboutWindow.ShowAsync(this, _services)),
            new(localization.T("L.GitHub"), () =>
                AppServices.OpenExternalUrl("https://github.com/RyzenWang/AirMarkdown"))
        };
        ShowMenu(_moreButton, entries);
    }
}
