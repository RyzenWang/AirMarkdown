using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

/// <summary>Edits the flat key/value pairs of a YAML front matter block.</summary>
public sealed class FrontMatterDialog : Window
{
    private readonly AppServices _services;
    private readonly StackPanel _rows;
    private readonly TextBlock _error;
    private readonly List<Row> _fieldRows = [];

    private sealed record Row(Grid Container, TextBox Key, TextBox Value);

    private FrontMatterDialog(AppServices services, IReadOnlyList<(string Key, string Value)> fields)
    {
        _services = services;
        Title = services.Localization.T("L.FrontMatterEdit");
        Width = 560;
        Height = 420;
        MinHeight = 300;
        CanResize = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = ThemeResources.Brush("Paper", Color.Parse("#F1EEE7"));

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto,Auto"),
            Margin = new Thickness(24)
        };
        var title = new TextBlock { FontSize = 18, FontWeight = FontWeight.SemiBold };
        LocalizationService.BindText(title, "L.FrontMatterEdit");
        root.Children.Add(title);

        _rows = new StackPanel { Spacing = 6, Margin = new Thickness(0, 14, 0, 0) };
        var scroll = new ScrollViewer
        {
            Content = _rows,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 0, 0, 8)
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        foreach (var field in fields)
        {
            AddRow(field.Key, field.Value);
        }

        _error = new TextBlock
        {
            FontSize = 12,
            Foreground = ThemeResources.Brush("Caution", Color.Parse("#B26B1F")),
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false
        };
        Grid.SetRow(_error, 2);
        root.Children.Add(_error);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 14, 0, 0)
        };
        var add = new Button { Content = Text("L.FrontMatterAddField"), MinWidth = 110, Height = 38 };
        add.Classes.Add("ghost");
        add.Click += (_, _) => AddRow(string.Empty, string.Empty);
        var cancel = new Button { Content = Text("L.Cancel"), MinWidth = 84 };
        cancel.Classes.Add("ghost");
        cancel.Click += (_, _) => Close(null);
        var save = new Button { Content = Text("L.Save"), MinWidth = 84 };
        save.Classes.Add("primary");
        save.Click += (_, _) => Submit();
        buttons.Children.Add(add);
        buttons.Children.Add(cancel);
        buttons.Children.Add(save);
        Grid.SetRow(buttons, 3);
        root.Children.Add(buttons);

        Content = root;
        Opened += (_, _) => save.Focus();
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close(null);
            }
        };
    }

    public static Task<string?> ShowAsync(
        Window owner,
        AppServices services,
        IReadOnlyList<(string Key, string Value)> fields)
    {
        var dialog = new FrontMatterDialog(services, fields);
        return dialog.ShowDialog<string?>(owner);
    }

    private void AddRow(string key, string value)
    {
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("150,*,32"),
            ColumnSpacing = 6
        };
        var keyBox = new TextBox { Text = key, PlaceholderText = _services.Localization.T("L.FrontMatterKey") };
        var valueBox = new TextBox { Text = value, PlaceholderText = _services.Localization.T("L.FrontMatterValue") };
        var remove = new Button { Content = "×", Width = 28, Height = 28, Padding = new Thickness(0) };
        remove.Classes.Add("icon");
        remove.Click += (_, _) =>
        {
            _fieldRows.RemoveAll(row => ReferenceEquals(row.Container, grid));
            _rows.Children.Remove(grid);
        };
        Grid.SetColumn(valueBox, 1);
        Grid.SetColumn(remove, 2);
        grid.Children.Add(keyBox);
        grid.Children.Add(valueBox);
        grid.Children.Add(remove);
        _rows.Children.Add(grid);
        _fieldRows.Add(new Row(grid, keyBox, valueBox));
    }

    private void Submit()
    {
        var fields = new List<(string Key, string Value)>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in _fieldRows)
        {
            var key = row.Key.Text?.Trim() ?? string.Empty;
            var value = row.Value.Text?.Trim() ?? string.Empty;
            if (key.Length == 0)
            {
                if (value.Length > 0)
                {
                    ShowError(_services.Localization.T("L.FrontMatterEmptyKey"));
                    return;
                }

                continue;
            }

            if (!keys.Add(key))
            {
                ShowError(_services.Localization.Format("L.FrontMatterDuplicateKey", key));
                return;
            }

            fields.Add((key, value));
        }

        var builder = new System.Text.StringBuilder("---\n");
        foreach (var (key, value) in fields)
        {
            builder.Append(key).Append(':');
            if (value.Length > 0)
            {
                builder.Append(' ').Append(value);
            }

            builder.Append('\n');
        }

        builder.Append("---");
        Close(builder.ToString());
    }

    private void ShowError(string message)
    {
        _error.Text = message;
        _error.IsVisible = true;
    }

    private static TextBlock Text(string key)
    {
        var block = new TextBlock();
        LocalizationService.BindText(block, key);
        return block;
    }
}
