using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

public enum UnsavedChoice
{
    Save,
    Discard,
    Cancel
}

public enum ExternalChoice
{
    Reload,
    Overwrite,
    SaveAs,
    Cancel
}

public sealed record DraftRecoveryResult(bool Restore, DraftRecord? Draft, bool DiscardAll);

public sealed class UnsavedChangesDialog : Window
{
    private UnsavedChoice _choice = UnsavedChoice.Cancel;

    private UnsavedChangesDialog(AppServices services, bool closeMode)
    {
        Title = services.Localization.T("L.UnsavedTitle");
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var stack = new StackPanel { Spacing = 0, Margin = new Thickness(24) };
        var title = Text("L.UnsavedTitle");
        title.FontSize = 19;
        title.FontWeight = FontWeight.SemiBold;
        title.TextWrapping = TextWrapping.Wrap;
        stack.Children.Add(title);

        var body = Text(closeMode ? "L.SaveBeforeClose" : "L.UnsavedBody");
        body.FontSize = 14;
        body.Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C"));
        body.TextWrapping = TextWrapping.Wrap;
        body.Margin = new Thickness(0, 8, 0, 22);
        stack.Children.Add(body);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var save = DialogButton("L.Save", "primary");
        save.Click += (_, _) => Finish(UnsavedChoice.Save);
        var discard = DialogButton("L.Discard", "ghost");
        discard.Classes.Add("danger");
        discard.Click += (_, _) => Finish(UnsavedChoice.Discard);
        var cancel = DialogButton("L.Cancel", "ghost");
        cancel.Click += (_, _) => Finish(UnsavedChoice.Cancel);
        buttons.Children.Add(save);
        buttons.Children.Add(discard);
        buttons.Children.Add(cancel);
        stack.Children.Add(buttons);
        Content = stack;

        Opened += (_, _) => save.Focus();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Finish(UnsavedChoice.Cancel);
            }
        };
    }

    public static Task<UnsavedChoice> ShowAsync(Window owner, AppServices services, bool closeMode = false)
    {
        var dialog = new UnsavedChangesDialog(services, closeMode);
        return dialog.ShowDialog<UnsavedChoice>(owner);
    }

    private void Finish(UnsavedChoice choice)
    {
        _choice = choice;
        Close(_choice);
    }

    internal void ChooseForTest(UnsavedChoice choice) => Finish(choice);

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }

    private static Button DialogButton(string key, string classes)
    {
        var button = new Button { Content = Text(key), MinWidth = 92 };
        button.Classes.Add(classes);
        if (classes == "ghost")
        {
            button.Height = 42;
        }

        return button;
    }
}

public sealed class ExternalChangeDialog : Window
{
    private ExternalChangeDialog(AppServices services)
    {
        Title = services.Localization.T("L.ExternalTitle");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var stack = new StackPanel { Spacing = 0, Margin = new Thickness(24) };
        var title = new TextBlock { FontSize = 19, FontWeight = FontWeight.SemiBold, TextWrapping = TextWrapping.Wrap };
        LocalizationService.BindText(title, "L.ExternalTitle");
        stack.Children.Add(title);
        var body = new TextBlock
        {
            FontSize = 14,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 8, 0, 22)
        };
        LocalizationService.BindText(body, "L.ExternalBody");
        stack.Children.Add(body);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var reload = new Button { Content = Text("L.Reload"), MinWidth = 92, Height = 42 };
        reload.Classes.Add("ghost");
        reload.Click += (_, _) => Close(ExternalChoice.Reload);
        var overwrite = new Button { Content = Text("L.Overwrite"), MinWidth = 92, Height = 42 };
        overwrite.Classes.Add("ghost");
        overwrite.Classes.Add("danger");
        overwrite.Click += (_, _) => Close(ExternalChoice.Overwrite);
        var saveAs = new Button { Content = Text("L.SaveAs"), MinWidth = 92 };
        saveAs.Classes.Add("primary");
        saveAs.Click += (_, _) => Close(ExternalChoice.SaveAs);
        var cancel = new Button { Content = Text("L.Cancel"), MinWidth = 92, Height = 42 };
        cancel.Classes.Add("ghost");
        cancel.Click += (_, _) => Close(ExternalChoice.Cancel);
        buttons.Children.Add(saveAs);
        buttons.Children.Add(reload);
        buttons.Children.Add(overwrite);
        buttons.Children.Add(cancel);
        stack.Children.Add(buttons);
        Content = stack;
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(ExternalChoice.Cancel);
            }
        };
    }

    public static Task<ExternalChoice> ShowAsync(Window owner, AppServices services)
    {
        var dialog = new ExternalChangeDialog(services);
        return dialog.ShowDialog<ExternalChoice>(owner);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}

public sealed class DraftRecoveryDialog : Window
{
    private readonly ListBox _list;
    private readonly IReadOnlyList<DraftRecord> _drafts;

    private DraftRecoveryDialog(AppServices services, IReadOnlyList<DraftRecord> drafts)
    {
        _drafts = drafts;
        Title = services.Localization.T("L.DraftTitle");
        Width = 560;
        Height = 420;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(24)
        };

        var header = new StackPanel { Spacing = 6 };
        var title = new TextBlock { FontSize = 19, FontWeight = FontWeight.SemiBold };
        LocalizationService.BindText(title, "L.DraftTitle");
        header.Children.Add(title);
        var body = new TextBlock
        {
            FontSize = 13,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextWrapping = TextWrapping.Wrap
        };
        LocalizationService.BindText(body, "L.DraftBody");
        header.Children.Add(body);
        grid.Children.Add(header);

        _list = new ListBox
        {
            ItemsSource = _drafts,
            SelectionMode = SelectionMode.Single,
            Margin = new Thickness(0, 18, 0, 18),
            ItemTemplate = new Avalonia.Controls.Templates.FuncDataTemplate<DraftRecord>(
                (draft, _) =>
                {
                    var stack = new StackPanel { Spacing = 2 };
                    stack.Children.Add(new TextBlock
                    {
                        Text = draft.DisplayName,
                        FontSize = 14,
                        FontWeight = FontWeight.SemiBold
                    });
                    stack.Children.Add(new TextBlock
                    {
                        Text = draft.SavedAtUtc.ToLocalTime().ToString("g"),
                        FontSize = 12,
                        Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A"))
                    });
                    return stack;
                },
                supportsRecycling: true)
        };
        _list.Classes.Add("sidebar");
        if (_drafts.Count > 0)
        {
            _list.SelectedIndex = 0;
        }

        Grid.SetRow(_list, 1);
        grid.Children.Add(_list);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        var restore = new Button { Content = Text("L.RestoreDraft"), MinWidth = 112 };
        restore.Classes.Add("primary");
        restore.Click += (_, _) => Restore();
        var discard = new Button { Content = Text("L.DiscardDraft"), MinWidth = 112, Height = 42 };
        discard.Classes.Add("ghost");
        discard.Classes.Add("danger");
        discard.Click += (_, _) => Close(new DraftRecoveryResult(false, null, true));
        var later = new Button { Content = Text("L.Cancel"), MinWidth = 80, Height = 42 };
        later.Classes.Add("ghost");
        later.Click += (_, _) => Close(new DraftRecoveryResult(false, null, false));
        buttons.Children.Add(restore);
        buttons.Children.Add(discard);
        buttons.Children.Add(later);
        Grid.SetRow(buttons, 2);
        grid.Children.Add(buttons);

        Content = grid;
        Opened += (_, _) => restore.Focus();
    }

    public static Task<DraftRecoveryResult> ShowAsync(
        Window owner,
        AppServices services,
        IReadOnlyList<DraftRecord> drafts)
    {
        var dialog = new DraftRecoveryDialog(services, drafts);
        return dialog.ShowDialog<DraftRecoveryResult>(owner);
    }

    private void Restore()
    {
        if (_list.SelectedItem is DraftRecord draft)
        {
            Close(new DraftRecoveryResult(true, draft, false));
        }
        else if (_drafts.Count > 0)
        {
            Close(new DraftRecoveryResult(true, _drafts[0], false));
        }
        else
        {
            Close(new DraftRecoveryResult(false, null, false));
        }
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}

public sealed class MessageDialog : Window
{
    private MessageDialog(AppServices services, string title, string message, string? detail)
    {
        Title = title;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var stack = new StackPanel { Spacing = 0, Margin = new Thickness(24) };
        stack.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 18,
            FontWeight = FontWeight.SemiBold,
            TextWrapping = TextWrapping.Wrap
        });
        stack.Children.Add(new SelectableTextBlock
        {
            Text = message,
            FontSize = 14,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 10, 0, 0)
        });
        if (!string.IsNullOrWhiteSpace(detail))
        {
            stack.Children.Add(new SelectableTextBlock
            {
                Text = detail,
                FontSize = 12,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 12, 0, 0)
            });
        }

        var ok = new Button { Content = Text("L.Ok"), MinWidth = 84, HorizontalAlignment = HorizontalAlignment.Right };
        ok.Classes.Add("primary");
        ok.Margin = new Thickness(0, 22, 0, 0);
        ok.Click += (_, _) => Close();
        stack.Children.Add(ok);
        Content = stack;
        Opened += (_, _) => ok.Focus();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
    }

    public static Task ShowAsync(Window owner, AppServices services, string title, string message, string? detail = null)
    {
        var dialog = new MessageDialog(services, title, message, detail);
        return dialog.ShowDialog(owner);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}

public sealed class AboutWindow : Window
{
    internal AboutWindow(AppServices services)
    {
        Title = services.Localization.T("L.AboutTitle");
        Width = 520;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var stack = new StackPanel { Spacing = 0, Margin = new Thickness(28) };
        var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        var mark = new Border
        {
            Width = 34,
            Height = 34,
            CornerRadius = new CornerRadius(9),
            Background = ThemeResources.Brush("Coral", Color.Parse("#E3563B")),
            Child = new TextBlock
            {
                Text = "¶",
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                Foreground = ThemeResources.Brush("OnCoral", Colors.White),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        brandRow.Children.Add(mark);
        var name = new TextBlock { Text = "AirMarkdown", FontSize = 22, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        brandRow.Children.Add(name);
        stack.Children.Add(brandRow);

        var version = new TextBlock
        {
            Text = services.Localization.Format("L.Version", AppServices.Version),
            FontSize = 12,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#6F665A")),
            Margin = new Thickness(0, 8, 0, 0)
        };
        stack.Children.Add(version);

        var body = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 14,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            Margin = new Thickness(0, 18, 0, 0)
        };
        LocalizationService.BindText(body, "L.AboutBody");
        stack.Children.Add(body);

        var privacy = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = 13,
            Foreground = ThemeResources.Brush("Teal", Color.Parse("#2E6F63")),
            Margin = new Thickness(0, 10, 0, 0)
        };
        LocalizationService.BindText(privacy, "L.AboutPrivacy");
        stack.Children.Add(privacy);

        var meta = new TextBlock
        {
            FontSize = 12.5,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 18, 0, 0),
            Text = "MIT · Avalonia 12.2 · AvaloniaEdit 12.0 · Markdig 1.6 · Inter · JetBrains Mono"
        };
        stack.Children.Add(meta);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 24, 0, 0)
        };
        var github = new Button { Content = new TextBlock { Text = "GitHub" }, MinWidth = 90, Height = 38 };
        github.Classes.Add("ghost");
        github.Click += (_, _) => AppServices.OpenExternalUrl("https://github.com/RyzenWang/AirMarkdown");
        var close = new Button { Content = Text("L.Close"), MinWidth = 84 };
        close.Classes.Add("primary");
        close.Click += (_, _) => Close();
        buttons.Children.Add(github);
        buttons.Children.Add(close);
        stack.Children.Add(buttons);

        Content = stack;
        Opened += (_, _) => close.Focus();
    }

    public static Task ShowAsync(Window owner, AppServices services)
    {
        var dialog = new AboutWindow(services);
        return dialog.ShowDialog(owner);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}

public sealed class HelpWindow : Window
{
    internal HelpWindow(AppServices services)
    {
        Title = services.Localization.T("L.HelpTitle");
        Width = 700;
        Height = 560;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var grid = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(24)
        };
        var title = new TextBlock { FontSize = 19, FontWeight = FontWeight.SemiBold };
        LocalizationService.BindText(title, "L.HelpTitle");
        grid.Children.Add(title);

        string Keys(string actionId)
        {
            var action = ShortcutCatalog.Actions.First(candidate => candidate.Id == actionId);
            var gestures = ShortcutCatalog.EffectiveGestures(services.Settings, action);
            return gestures.Count == 0
                ? services.Localization.T("L.ShortcutUnbound")
                : string.Join(" / ", gestures);
        }

        var rows = new List<(string Key, string Action)>
        {
            ($"{Keys("openFile")} / {Keys("openFolder")}", "L.ShortcutOpen"),
            (Keys("newTab"), "L.ShortcutNew"),
            ($"{Keys("save")} / {Keys("saveAs")}", "L.ShortcutSave"),
            ($"{Keys("find")} / {Keys("replace")}", "L.ShortcutFind"),
            (Keys("commandPalette"), "L.ShortcutCommand"),
            (Keys("folderSearch"), "L.ShortcutFolderSearch"),
            ("F3 / Shift+F3", "L.ShortcutFind"),
            (Keys("toggleView"), "L.ShortcutView"),
            ("Ctrl+B / Ctrl+I / Ctrl+K / Ctrl+Shift+K", "L.ShortcutFormat"),
            (Keys("toggleLanguage"), "L.ShortcutLanguage"),
            (Keys("insertToc"), "L.ShortcutToc"),
            (Keys("copyAnchor"), "L.ShortcutAnchor"),
            ("Alt+Enter / Alt+Backspace", "L.ShortcutTableRow"),
            ("Alt+Right / Alt+Left", "L.ShortcutTableColumn"),
            ("Alt+A", "L.ShortcutTableAlign"),
            ("Ctrl+1 … Ctrl+6", "L.ShortcutHeading"),
            ("Ctrl+Shift+8 / Ctrl+Shift+7", "L.ShortcutLists"),
            ("Ctrl+Shift+Q", "L.ShortcutQuote"),
            ("Ctrl+Shift+X", "L.ShortcutTask"),
            ("Ctrl+Shift+H", "L.ShortcutRule"),
            ("Ctrl+Shift+C", "L.ShortcutInlineCode"),
            ("Ctrl+Shift+I", "L.ShortcutImage"),
            ("Ctrl+Shift+M", "L.ShortcutTable"),
            ("F5", "L.ShortcutRefresh"),
            (Keys("print"), "L.Print"),
            ($"{Keys("focusMode")} / Esc", "L.ShortcutFocus"),
            (Keys("closeTab"), "L.ShortcutClose"),
            ("Ctrl+= / Ctrl+- / Ctrl+0", "L.ShortcutZoom"),
            ("Tab / Shift+Tab", "L.ShortcutTab"),
            (Keys("toggleHelp"), "L.ShortcutShortcuts")
        };

        foreach (var extraId in new[] { "toggleSidebar", "localHistory", "toggleTheme" })
        {
            var action = ShortcutCatalog.Actions.First(candidate => candidate.Id == extraId);
            var gestures = ShortcutCatalog.EffectiveGestures(services.Settings, action);
            if (gestures.Count > 0)
            {
                rows.Add((string.Join(" / ", gestures), action.NameKey));
            }
        }

        var hint = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
            Margin = new Thickness(0, 6, 0, 0)
        };
        LocalizationService.BindText(hint, "L.HelpCustomize");
        Grid.SetRow(hint, 1);
        grid.Children.Add(hint);

        var list = new StackPanel { Spacing = 0, Margin = new Thickness(0, 18, 0, 12) };
        foreach (var (keys, actionKey) in rows)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("330,*"),
                Margin = new Thickness(0, 5)
            };
            row.Children.Add(new TextBlock
            {
                Text = keys,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                FontSize = 12.5,
                Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#69645C")),
                TextWrapping = TextWrapping.Wrap
            });
            var action = new TextBlock { FontSize = 13 };
            LocalizationService.BindText(action, actionKey);
            Grid.SetColumn(action, 1);
            row.Children.Add(action);
            list.Children.Add(row);
        }

        var scroll = new ScrollViewer { Content = list };
        Grid.SetRow(scroll, 1);
        scroll.Margin = new Thickness(0, 26, 0, 0);
        grid.Children.Add(scroll);

        var close = new Button
        {
            Content = Text("L.Ok"),
            MinWidth = 84,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        close.Classes.Add("primary");
        close.Click += (_, _) => Close();
        Grid.SetRow(close, 2);
        grid.Children.Add(close);
        Content = grid;
        Opened += (_, _) => close.Focus();
    }

    public static Task ShowAsync(Window owner, AppServices services)
    {
        var dialog = new HelpWindow(services);
        return dialog.ShowDialog(owner);
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
