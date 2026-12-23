using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;
using AvaloniaShape = Avalonia.Controls.Shapes.Path;

namespace AirMarkdown.App.Views;

public sealed partial class MainWindow
{
    private Popup? _openMenu;

    private sealed record MenuEntry(
        string Label,
        Action? Action = null,
        string? Shortcut = null,
        string? IconKey = null,
        string? Value = null,
        bool IsSelected = false,
        IReadOnlyList<MenuEntry>? Children = null,
        bool SeparatorBefore = false);

    private void ShowMenu(
        Control anchor,
        IReadOnlyList<MenuEntry> entries,
        string? title = null,
        string? caption = null,
        double minWidth = 230,
        double maxHeight = 0)
    {
        _openMenu?.Close();
        var panel = new StackPanel { Spacing = 2, MinWidth = minWidth, MaxWidth = 360 };
        if (!string.IsNullOrEmpty(title) || !string.IsNullOrEmpty(caption))
        {
            panel.Children.Add(BuildMenuHeader(title, caption));
        }

        Popup? popup = null;
        foreach (var entry in entries)
        {
            if (entry.SeparatorBefore)
            {
                panel.Children.Add(MenuDivider());
            }

            panel.Children.Add(entry.Children is { Count: > 0 }
                ? BuildSubmenu(entry, () => popup)
                : BuildMenuAction(entry, () => popup));
        }

        Control content = panel;
        if (maxHeight > 0)
        {
            content = new ScrollViewer
            {
                Content = panel,
                MaxHeight = maxHeight,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(0)
            };
        }

        var border = new Border
        {
            Child = content,
            Background = MenuBrush("Surface"),
            BorderBrush = MenuBrush("BorderStrong"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(13),
            Padding = new Thickness(6),
            MinWidth = minWidth,
            BoxShadow = BoxShadows.Parse("0 12 32 0 #1F0B1B33")
        };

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
        PopupChrome.ApplyToNativePopup(popup);
    }

    // Popup content can be hosted in a separate root where dynamic resource lookups are not
    // yet resolved. Menus are rebuilt every time they open, so resolve the current theme once
    // here and give every icon and text element a concrete brush.
    private static IBrush MenuBrush(string key)
    {
        var fallback = key switch
        {
            "InkSecondary" => Color.Parse("#5D6F87"),
            "InkTertiary" => Color.Parse("#66788E"),
            "Coral" => Color.Parse("#3473F2"),
            "Border" => Color.Parse("#D8E5F6"),
            "BorderStrong" => Color.Parse("#B8CDEB"),
            _ => Color.Parse("#17263B")
        };
        return ThemeResources.Brush(key, fallback);
    }

    private static Border MenuGlyph(
        string geometryKey,
        double width,
        double height,
        string brushKey,
        double strokeThickness = 1.55)
    {
        var geometry = ThemeResources.Geometry(geometryKey);
        if (geometry is null)
        {
            return new Border { Width = width, Height = height };
        }

        // Shape.Stretch aligns a non-square geometry to the top-left of its box. Scale a
        // tightly-bounded path inside a centered Viewbox instead, so wide icons such as the
        // keyboard and folder do not sit above the label. Keep stroke clearance inside the
        // Viewbox so the outer half of round strokes is not clipped.
        var bounds = geometry.Bounds;
        var clearance = strokeThickness / 2 + 0.35;
        var contentWidth = Math.Max(1, width - clearance * 2);
        var contentHeight = Math.Max(1, height - clearance * 2);
        var scale = Math.Min(contentWidth / bounds.Width, contentHeight / bounds.Height);
        var padding = clearance / scale;
        var path = new AvaloniaShape
        {
            Data = geometry,
            Stroke = MenuBrush(brushKey),
            StrokeThickness = strokeThickness / scale,
            StrokeLineCap = PenLineCap.Round,
            StrokeJoin = PenLineJoin.Round,
            Stretch = Stretch.Uniform,
            Width = bounds.Width,
            Height = bounds.Height
        };
        var canvas = new Canvas
        {
            Width = bounds.Width + padding * 2,
            Height = bounds.Height + padding * 2
        };
        Canvas.SetLeft(path, padding);
        Canvas.SetTop(path, padding);
        canvas.Children.Add(path);
        var viewbox = new Viewbox
        {
            Width = width,
            Height = height,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = canvas
        };
        // Viewbox arranges a non-square child at its natural aspect and shrinks its own
        // bounds. The fixed-size wrapper keeps every leading icon in the same layout slot.
        return new Border
        {
            Width = width,
            Height = height,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = viewbox
        };
    }

    private static Control BuildMenuHeader(string? title, string? caption)
    {
        var header = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            // Align the title with the leading icon box, and the caption with the
            // right-hand shortcut / value column.
            Margin = new Thickness(19, 4, 10, 6)
        };
        if (!string.IsNullOrEmpty(title))
        {
            header.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeight.SemiBold,
                Foreground = MenuBrush("Ink"),
                VerticalAlignment = VerticalAlignment.Center
            });
        }

        if (!string.IsNullOrEmpty(caption))
        {
            var captionText = new TextBlock
            {
                Text = caption,
                FontSize = 10.5,
                Foreground = MenuBrush("InkTertiary"),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(captionText, 1);
            header.Children.Add(captionText);
        }

        return header;
    }

    private static Border MenuDivider()
    {
        var divider = new Border
        {
            Height = 1,
            Margin = new Thickness(8, 5),
            Background = MenuBrush("Border"),
            Opacity = 0.7
        };
        return divider;
    }

    private Button BuildMenuAction(MenuEntry entry, Func<Popup?> getPopup)
    {
        var rich = !string.IsNullOrEmpty(entry.IconKey);
        var content = rich ? BuildRichMenuContent(entry, trailing: null, isChild: false) : BuildPlainMenuContent(entry);
        var button = BuildMenuButton(content, entry.Label, rich ? 36 : 32, rich ? new Thickness(9, 0, 10, 0) : new Thickness(9, 0));
        var captured = entry;
        button.Click += (_, _) =>
        {
            getPopup()?.Close();
            captured.Action?.Invoke();
        };
        return button;
    }

    private Button BuildMenuButton(Control content, string automationName, double height, Thickness padding)
    {
        var button = new Button
        {
            Content = content,
            Height = height,
            Padding = padding,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(8),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        button.Classes.Add("menuItem");
        AutomationProperties.SetName(button, automationName);
        return button;
    }

    private static Control BuildPlainMenuContent(MenuEntry entry)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        row.Children.Add(new TextBlock
        {
            Text = entry.Label,
            FontSize = 12.5,
            Foreground = MenuBrush("Ink"),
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
                Foreground = MenuBrush("InkTertiary"),
                Margin = new Thickness(18, 0, 2, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(shortcut, 1);
            row.Children.Add(shortcut);
        }

        return row;
    }

    private static Control BuildRichMenuContent(MenuEntry entry, Control? trailing, bool isChild)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("38,*,Auto,Auto") };
        if (!string.IsNullOrEmpty(entry.IconKey))
        {
            row.Children.Add(MenuGlyph(
                entry.IconKey,
                isChild ? 17 : 18,
                isChild ? 17 : 18,
                entry.IsSelected ? "Coral" : "InkSecondary"));
        }

        var label = new TextBlock
        {
            Text = entry.Label,
            FontSize = 12.5,
            FontWeight = entry.IsSelected ? FontWeight.SemiBold : FontWeight.Normal,
            Foreground = MenuBrush(entry.IsSelected ? "Coral" : "Ink"),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        Grid.SetColumn(label, 1);
        row.Children.Add(label);

        var metaText = !string.IsNullOrEmpty(entry.Value) ? entry.Value : entry.Shortcut;
        if (!string.IsNullOrEmpty(metaText))
        {
            var isShortcut = string.IsNullOrEmpty(entry.Value);
            var meta = new TextBlock
            {
                Text = metaText,
                FontFamily = isShortcut
                    ? ThemeResources.Font("MonoFont", FontFamily.Default)
                    : ThemeResources.Font("UiFont", FontFamily.Default),
                FontSize = isShortcut ? 10 : 11,
                Foreground = MenuBrush("InkTertiary"),
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(meta, 2);
            row.Children.Add(meta);
        }

        if (trailing is not null)
        {
            Grid.SetColumn(trailing, 3);
            row.Children.Add(trailing);
        }

        return row;
    }

    private Control BuildSubmenu(MenuEntry entry, Func<Popup?> getPopup)
    {
        var chevron = MenuGlyph("IconChevronRight", 8, 14, "InkTertiary", strokeThickness: 1.4);
        var chevronPath = (AvaloniaShape)((Canvas)((Viewbox)chevron.Child!).Child!).Children[0];
        chevron.Margin = new Thickness(6, 0, 0, 0);
        var content = BuildRichMenuContent(entry, chevron, isChild: false);
        var automationName = string.IsNullOrEmpty(entry.Value) ? entry.Label : $"{entry.Label}, {entry.Value}";
        var button = BuildMenuButton(content, automationName, 36, new Thickness(9, 0, 10, 0));

        var choices = new StackPanel
        {
            Spacing = 1,
            Margin = new Thickness(24, 0, 0, 3),
            IsVisible = false
        };
        foreach (var choice in entry.Children!)
        {
            var check = choice.IsSelected ? MenuGlyph("IconCheck", 16, 16, "Coral") : null;
            if (check is not null)
            {
                check.Margin = new Thickness(6, 0, 0, 0);
            }

            var choiceContent = BuildRichMenuContent(choice, check, isChild: true);
            var choiceButton = BuildMenuButton(choiceContent, choice.Label, 32, new Thickness(7, 0, 10, 0));
            var captured = choice;
            choiceButton.Click += (_, _) =>
            {
                getPopup()?.Close();
                captured.Action?.Invoke();
            };
            choices.Children.Add(choiceButton);
        }

        button.Click += (_, _) =>
        {
            choices.IsVisible = !choices.IsVisible;
            chevronPath.Data = ThemeResources.Geometry(
                choices.IsVisible ? "IconChevronDown" : "IconChevronRight");
        };

        var container = new StackPanel { Spacing = 2 };
        container.Children.Add(button);
        container.Children.Add(choices);
        return container;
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
        var isDark = _services.Theme.IsDark;
        var isChinese = _services.Localization.Language == LocalizationService.ChineseSimplified;
        var languageValue = isChinese
            ? localization.T("L.LanguageChinese")
            : localization.T("L.LanguageEnglish");
        var themeValue = isDark ? localization.T("L.ThemeDark") : localization.T("L.ThemeLight");
        var entries = new List<MenuEntry>
        {
            new(localization.T("L.ExportHtml"), () => _ = ExportHtmlAsync(), IconKey: "IconExport"),
            new(localization.T("L.Print"), () => _ = PrintAsync(), ShortcutHintOrNull("print"), IconKey: "IconPrint"),
            new(localization.T("L.LocalHistory"), ShowLocalHistory, ShortcutHintOrNull("localHistory"), IconKey: "IconHistory"),
            new(
                localization.T("L.Language"),
                IconKey: "IconLanguage",
                Value: languageValue,
                SeparatorBefore: true,
                Children:
                [
                    new(
                        localization.T("L.LanguageChinese"),
                        () => SetInterfaceLanguage(LocalizationService.ChineseSimplified),
                        IconKey: "IconLanguage",
                        IsSelected: isChinese),
                    new(
                        localization.T("L.LanguageEnglish"),
                        () => SetInterfaceLanguage(LocalizationService.English),
                        IconKey: "IconLanguage",
                        IsSelected: !isChinese)
                ]),
            new(
                localization.T("L.Theme"),
                IconKey: isDark ? "IconSun" : "IconMoon",
                Value: themeValue,
                Children:
                [
                    new(
                        localization.T("L.ThemeLight"),
                        () => _services.SetTheme(ThemeService.LightMode),
                        IconKey: "IconSun",
                        IsSelected: !isDark),
                    new(
                        localization.T("L.ThemeDark"),
                        () => _services.SetTheme(ThemeService.DarkMode),
                        IconKey: "IconMoon",
                        IsSelected: isDark)
                ]),
            new(
                localization.T("L.Settings"),
                () => _ = SettingsWindow.ShowAsync(this, _services),
                IconKey: "IconSettings",
                SeparatorBefore: true),
            new(
                localization.T("L.Shortcuts"),
                () => _ = HelpWindow.ShowAsync(this, _services),
                ShortcutHintOrNull("toggleHelp"),
                IconKey: "IconKeyboard"),
            new(localization.T("L.About"), () => _ = AboutWindow.ShowAsync(this, _services), IconKey: "IconInfo"),
            new(
                localization.T("L.GitHub"),
                () => AppServices.OpenExternalUrl("https://github.com/RyzenWang/AirMarkdown"),
                IconKey: "IconGithub")
        };

        var maxHeight = Bounds.Height > 0 ? Math.Max(220, Bounds.Height - 92) : 0;
        ShowMenu(
            _moreButton,
            entries,
            localization.T("L.More"),
            localization.T("L.MoreSubtitle"),
            minWidth: 286,
            maxHeight: maxHeight);
    }
}
