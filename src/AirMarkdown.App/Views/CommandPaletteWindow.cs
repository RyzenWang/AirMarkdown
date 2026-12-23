using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AvaloniaPath = Avalonia.Controls.Shapes.Path;
using AvaloniaShape = Avalonia.Controls.Shapes.Shape;

namespace AirMarkdown.App.Views;

internal sealed record CommandPaletteItem(
    string Title,
    string Subtitle,
    string IconKey,
    string? Shortcut,
    Action Invoke);

/// <summary>The quick-open / command surface. One search box, files and commands in one list.</summary>
public sealed class CommandPaletteWindow : Window
{
    private readonly IReadOnlyList<CommandPaletteItem> _allItems;
    private readonly ObservableCollection<CommandPaletteItem> _items = [];
    private readonly TextBox _input;
    private readonly ListBox _list;
    private readonly TextBlock _emptyText;
    private readonly LocalizationService _localization;
    private readonly bool _reduceMotion;
    private readonly Border _panel;
    private DispatcherTimer? _deactivationCloseTimer;

    internal TextBox SearchBoxForTest => _input;

    internal IReadOnlyList<CommandPaletteItem> AllItemsForTest => _allItems;

    internal CommandPaletteWindow(
        Window owner,
        LocalizationService localization,
        IReadOnlyList<CommandPaletteItem> items,
        bool reduceMotion = false)
    {
        _localization = localization;
        _allItems = items;
        _reduceMotion = reduceMotion;

        Title = localization.T("L.CommandPalette");
        Width = 620;
        Height = 520;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        WindowDecorations = WindowDecorations.None;
        Background = Brushes.Transparent;
        // The rounded panel paints its own surface; an opaque fallback would fill its corners.
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Classes.Add("paletteWindow");

        var panel = new Border
        {
            CornerRadius = new CornerRadius(18),
            BorderThickness = new Thickness(1),
            ClipToBounds = true,
            Child = null
        };
        ThemeResources.SetDynamic(panel, Border.BackgroundProperty, "Surface");
        ThemeResources.SetDynamic(panel, Border.BorderBrushProperty, "BorderStrong");

        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };

        var searchRow = new Border
        {
            Padding = new Thickness(15, 12, 14, 12),
            BorderThickness = new Thickness(0, 0, 0, 1)
        };
        ThemeResources.SetDynamic(searchRow, Border.BorderBrushProperty, "Border");

        var searchGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
        var searchIcon = CreateIcon("IconSearch", 17, "Coral");
        searchIcon.Margin = new Thickness(0, 0, 2, 0);
        searchIcon.VerticalAlignment = VerticalAlignment.Center;
        searchGrid.Children.Add(searchIcon);
        _input = new TextBox
        {
            FontSize = 15,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(10, 4, 10, 4),
            MinHeight = 30,
            PlaceholderText = localization.T("L.CommandPlaceholder")
        };
        LocalizationService.Bind(_input, AutomationProperties.NameProperty, "L.CommandPlaceholder");
        Grid.SetColumn(_input, 1);
        searchGrid.Children.Add(_input);
        searchRow.Child = searchGrid;
        grid.Children.Add(searchRow);

        _list = new ListBox
        {
            ItemsSource = _items,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 6, 8, 8),
            SelectionMode = SelectionMode.Single,
            ItemTemplate = new FuncDataTemplate<CommandPaletteItem>(
                (item, _) => item is null ? new Border() : BuildRow(item),
                supportsRecycling: false)
        };
        Grid.SetRow(_list, 1);
        grid.Children.Add(_list);

        _emptyText = new TextBlock
        {
            Text = localization.T("L.CommandNoResults"),
            FontSize = 12.5,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 26, 0, 0),
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            IsVisible = false,
            IsHitTestVisible = false
        };
        Grid.SetRow(_emptyText, 1);
        grid.Children.Add(_emptyText);

        var footer = new Border
        {
            Padding = new Thickness(16, 8, 16, 10),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Child = new TextBlock
            {
                Text = "↑↓   ↵   Esc",
                FontSize = 10.5,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E"))
            }
        };
        ThemeResources.SetDynamic(footer, Border.BorderBrushProperty, "Border");
        Grid.SetRow(footer, 2);
        grid.Children.Add(footer);

        panel.Child = grid;
        _panel = panel;
        if (!reduceMotion)
        {
            panel.Opacity = 0;
            panel.Transitions =
            [
                new DoubleTransition
                {
                    Property = OpacityProperty,
                    Duration = TimeSpan.FromMilliseconds(140)
                }
            ];
        }

        Content = panel;

        _input.TextChanged += (_, _) => ApplyFilter();
        _input.AddHandler(KeyDownEvent, OnPaletteKeyDown, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _list.DoubleTapped += (_, _) => InvokeSelected();
        _list.SelectionChanged += (_, _) => { };

        Opened += (_, _) =>
        {
            ApplyFilter();
            _input.Focus();
            if (!_reduceMotion && _panel.Opacity < 1)
            {
                Dispatcher.UIThread.Post(() => _panel.Opacity = 1, DispatcherPriority.Background);
            }
        };
        Deactivated += (_, _) =>
        {
            // Clicking the owner window both deactivates this window and delivers a pointer
            // event to the owner's scrim. Delay closing slightly so the scrim can receive
            // that first click; clicking another app or the desktop still closes after 180 ms.
            if (!IsVisible)
            {
                return;
            }

            _deactivationCloseTimer?.Stop();
            _deactivationCloseTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromMilliseconds(180)
            };
            _deactivationCloseTimer.Tick += (_, _) =>
            {
                _deactivationCloseTimer?.Stop();
                if (IsVisible && !IsActive)
                {
                    Close();
                }
            };
            _deactivationCloseTimer.Start();
        };
        Activated += (_, _) => _deactivationCloseTimer?.Stop();
        Closed += (_, _) => _deactivationCloseTimer?.Stop();
        ApplyFilter();
    }

    private void OnPaletteKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }

        if (e.Key == Key.Down)
        {
            e.Handled = true;
            _list.SelectedIndex = Math.Min(_items.Count - 1, _list.SelectedIndex + 1);
            return;
        }

        if (e.Key == Key.Up)
        {
            e.Handled = true;
            _list.SelectedIndex = Math.Max(0, _list.SelectedIndex - 1);
            return;
        }

        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            InvokeSelected();
        }
    }

    private void ApplyFilter()
    {
        var query = _input.Text?.Trim() ?? string.Empty;
        var filtered = query.Length == 0
            ? _allItems
            : _allItems.Where(item =>
                    item.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    item.Subtitle.Contains(query, StringComparison.OrdinalIgnoreCase))
                .ToArray();

        _items.Clear();
        foreach (var item in filtered.Take(300))
        {
            _items.Add(item);
        }

        _emptyText.IsVisible = _items.Count == 0;
        _list.SelectedIndex = _items.Count > 0 ? 0 : -1;
    }

    private void InvokeSelected()
    {
        if (_list.SelectedItem is not CommandPaletteItem item)
        {
            return;
        }

        Close();
        Dispatcher.UIThread.Post(item.Invoke, DispatcherPriority.Background);
    }

    private Control BuildRow(CommandPaletteItem item)
    {
        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
            MinHeight = 46,
            VerticalAlignment = VerticalAlignment.Center
        };

        var iconHost = new Border
        {
            Width = 28,
            Height = 28,
            CornerRadius = new CornerRadius(8),
            VerticalAlignment = VerticalAlignment.Center,
            Child = CreateIcon(item.IconKey, 15, "Coral")
        };
        ThemeResources.SetDynamic(iconHost, Border.BackgroundProperty, "CoralSoft");
        iconHost.Margin = new Thickness(0, 0, 10, 0);
        row.Children.Add(iconHost);

        var text = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = item.Title,
            FontSize = 13,
            FontWeight = FontWeight.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        text.Children.Add(new TextBlock
        {
            Text = item.Subtitle,
            FontSize = 10.5,
            Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E")),
            TextTrimming = TextTrimming.CharacterEllipsis
        });
        Grid.SetColumn(text, 1);
        row.Children.Add(text);

        if (!string.IsNullOrEmpty(item.Shortcut))
        {
            var shortcutHost = new Border
            {
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(5, 2),
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = item.Shortcut,
                    FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                    FontSize = 9.5,
                    Foreground = ThemeResources.Brush("InkTertiary", Color.Parse("#66788E"))
                }
            };
            ThemeResources.SetDynamic(shortcutHost, Border.BackgroundProperty, "SurfaceAlt");
            Grid.SetColumn(shortcutHost, 2);
            row.Children.Add(shortcutHost);
        }

        return row;
    }

    private static Control CreateIcon(string geometryKey, double size, string brushKey) =>
        new IconVisual(geometryKey, size, brushKey);
}
