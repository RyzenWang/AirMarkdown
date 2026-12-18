using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using System.Text;
using AirMarkdown.App.Services;
using AirMarkdown.Core.Documents;
using AirMarkdown.Core.Files;

namespace AirMarkdown.App.Views;

/// <summary>Lists the bounded local snapshots of one document and restores a selected one.</summary>
public sealed class HistoryWindow : Window
{
    private readonly AppServices _services;
    private readonly ListBox _list;
    private readonly TextBox _preview;
    private readonly TextBlock _diffSummary;
    private readonly Button _restore;
    private readonly IReadOnlyList<HistoryRecord> _records;
    private readonly string _currentText;

    internal HistoryWindow(
        AppServices services,
        IReadOnlyList<HistoryRecord> records,
        string currentText,
        Action<HistoryRecord> restore)
    {
        _services = services;
        _records = records;
        _currentText = currentText;

        Title = services.Localization.T("L.HistoryTitle");
        Width = 880;
        Height = 580;
        MinWidth = 700;
        MinHeight = 440;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeResources.SetDynamic(this, BackgroundProperty, "Paper");

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(22)
        };

        var header = new StackPanel { Spacing = 3 };
        header.Children.Add(new TextBlock
        {
            Text = services.Localization.T("L.HistoryTitle"),
            FontSize = 20,
            FontWeight = FontWeight.SemiBold
        });
        header.Children.Add(new TextBlock
        {
            Text = services.Localization.T("L.HistoryHint"),
            FontSize = 12,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87")),
            TextWrapping = TextWrapping.Wrap
        });
        root.Children.Add(header);

        var content = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("250,16,*"),
            Margin = new Thickness(0, 16, 0, 14)
        };

        _list = new ListBox
        {
            ItemsSource = records,
            SelectionMode = SelectionMode.Single,
            Background = ThemeResources.Brush("SurfaceAlt", Color.Parse("#F3F8FF")),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(6)
        };
        _list.ItemTemplate = new FuncDataTemplate<HistoryRecord>(
            (record, _) => record is null ? new Border() : BuildRow(record),
            supportsRecycling: true);
        _list.SelectionChanged += (_, _) => UpdatePreview();
        content.Children.Add(_list);

        _diffSummary = new TextBlock
        {
            FontSize = 11.5,
            Margin = new Thickness(2, 0, 2, 8),
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87")),
            TextWrapping = TextWrapping.Wrap
        };
        _preview = new TextBox
        {
            IsReadOnly = true,
            AcceptsReturn = true,
            TextWrapping = TextWrapping.NoWrap,
            FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
            FontSize = 12.5,
            Background = ThemeResources.Brush("Surface", Color.Parse("#FFFFFF")),
            BorderBrush = ThemeResources.Brush("Border", Color.Parse("#D8E5F6")),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14)
        };
        var previewHost = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        previewHost.Children.Add(_diffSummary);
        Grid.SetRow(_preview, 1);
        previewHost.Children.Add(_preview);
        Grid.SetColumn(previewHost, 2);
        content.Children.Add(previewHost);

        Grid.SetRow(content, 1);
        root.Children.Add(content);

        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        _restore = new Button
        {
            Content = new TextBlock { Text = services.Localization.T("L.RestoreVersion") },
            IsEnabled = false,
            Height = 36
        };
        _restore.Classes.Add("primary");
        _restore.Click += async (_, _) => await RestoreAsync(restore);

        var close = new Button
        {
            Content = new TextBlock { Text = services.Localization.T("L.Close") },
            Height = 36,
            Margin = new Thickness(8, 0, 0, 0)
        };
        close.Classes.Add("ghost");
        close.Click += (_, _) => Close();

        Grid.SetColumn(_restore, 1);
        footer.Children.Add(_restore);
        Grid.SetColumn(close, 2);
        footer.Children.Add(close);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;

        if (records.Count > 0)
        {
            _list.SelectedIndex = 0;
        }
        else
        {
            _diffSummary.Text = string.Empty;
            _preview.Text = services.Localization.T("L.HistoryEmpty");
        }
    }

    private Control BuildRow(HistoryRecord record)
    {
        var panel = new StackPanel { Spacing = 2, Margin = new Thickness(4, 6) };
        panel.Children.Add(new TextBlock
        {
            Text = record.SavedAtUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),
            FontSize = 12.5,
            FontWeight = FontWeight.SemiBold
        });
        panel.Children.Add(new TextBlock
        {
            Text = $"{SourceLabel(record.Source)} · {_services.Localization.Format("L.Characters", record.Characters)}",
            FontSize = 10.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E"))
        });
        return panel;
    }

    private string SourceLabel(string source) => source switch
    {
        "before-save" => _services.Localization.T("L.HistorySourceBeforeSave"),
        "external-overwrite" => _services.Localization.T("L.HistorySourceExternal"),
        _ => _services.Localization.T("L.HistorySourceSave")
    };

    private void UpdatePreview()
    {
        if (_list.SelectedItem is not HistoryRecord record)
        {
            _preview.Text = _services.Localization.T("L.HistoryEmpty");
            _diffSummary.Text = string.Empty;
            _restore.IsEnabled = false;
            return;
        }

        var lines = TextDiff.Compare(_currentText, record.Text);
        var removed = lines.Count(line => line.Kind == TextDiffLineKind.Removed);
        var added = lines.Count(line => line.Kind == TextDiffLineKind.Added);
        var builder = new StringBuilder();
        foreach (var line in lines)
        {
            if (line.Kind == TextDiffLineKind.Omitted)
            {
                builder.Append(_services.Localization.Format("L.HistoryDiffOmitted", line.Text));
            }
            else
            {
                builder.Append(line.Kind switch
                {
                    TextDiffLineKind.Removed => "- ",
                    TextDiffLineKind.Added => "+ ",
                    _ => "  "
                });
                builder.Append(line.Text);
            }

            builder.Append('\n');
        }

        _diffSummary.Text = _services.Localization.Format("L.HistoryDiffSummary", removed, added);
        _preview.Text = builder.ToString();
        _restore.IsEnabled = true;
    }

    private async Task RestoreAsync(Action<HistoryRecord> restore)
    {
        if (_list.SelectedItem is not HistoryRecord record)
        {
            return;
        }

        var confirmed = await ConfirmDialog.ShowAsync(
            this,
            _services,
            "L.RestoreVersion",
            _services.Localization.T("L.RestoreVersionConfirm"));
        if (!confirmed)
        {
            return;
        }

        Close();
        restore(record);
    }

    internal static Task ShowAsync(
        Window owner,
        AppServices services,
        string path,
        string currentText,
        Action<HistoryRecord> restore)
    {
        var records = services.History.List(path);
        var window = new HistoryWindow(services, records, currentText, restore);
        return window.ShowDialog(owner);
    }
}
