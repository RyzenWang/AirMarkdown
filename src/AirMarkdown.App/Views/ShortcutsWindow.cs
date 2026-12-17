using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using AirMarkdown.App.Services;

namespace AirMarkdown.App.Views;

/// <summary>
/// Records and resets user shortcuts. Recording is a modal key-capture mode: the next real
/// chord is validated, checked against all other commands and fixed editing shortcuts, then
/// saved immediately through AppSettings.
/// </summary>
public sealed class ShortcutsWindow : Window
{
    private readonly AppServices _services;
    private readonly Dictionary<string, Button> _gestureButtons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Button> _resetButtons = new(StringComparer.Ordinal);
    private readonly TextBlock _status;
    private string? _recordingId;

    internal ShortcutsWindow(AppServices services)
    {
        _services = services;
        Title = services.Localization.T("L.ShortcutsTitle");
        Width = 680;
        Height = 660;
        MinWidth = 560;
        MinHeight = 480;
        CanResize = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ThemeResources.SetDynamic(this, BackgroundProperty, "Paper");

        var root = new Grid
        {
            RowDefinitions = new RowDefinitions("Auto,*,Auto"),
            Margin = new Thickness(24)
        };

        var header = new StackPanel { Spacing = 5 };
        var title = new TextBlock
        {
            Text = services.Localization.T("L.ShortcutsTitle"),
            FontSize = 22,
            FontWeight = FontWeight.SemiBold
        };
        header.Children.Add(title);
        var hint = new TextBlock
        {
            Text = services.Localization.T("L.ShortcutsHint"),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"))
        };
        header.Children.Add(hint);
        root.Children.Add(header);

        var list = new StackPanel { Spacing = 2, Margin = new Thickness(0, 14, 0, 10) };
        var line = new Border
        {
            Height = 1,
            Background = ThemeResources.Brush("Border", Color.Parse("#DDE6F1")),
            Margin = new Thickness(0, 0, 0, 5)
        };
        list.Children.Add(line);

        foreach (var action in ShortcutCatalog.Actions)
        {
            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                ColumnSpacing = 8,
                MinHeight = 40
            };
            var name = new TextBlock
            {
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center,
                Text = services.Localization.T(action.NameKey),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            row.Children.Add(name);

            var gesture = new Button
            {
                MinWidth = 188,
                Height = 32,
                Padding = new Thickness(10, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                FontSize = 12.5,
                Focusable = true
            };
            var captured = action;
            gesture.Click += (_, _) => BeginRecording(captured);
            Grid.SetColumn(gesture, 1);
            row.Children.Add(gesture);
            _gestureButtons[action.Id] = gesture;

            var reset = new Button
            {
                Content = services.Localization.T("L.ShortcutReset"),
                Height = 32,
                MinWidth = 76,
                Padding = new Thickness(9, 0)
            };
            reset.Classes.Add("ghost");
            reset.Click += (_, _) => ResetAction(captured);
            Grid.SetColumn(reset, 2);
            row.Children.Add(reset);
            _resetButtons[action.Id] = reset;

            list.Children.Add(row);
        }

        var scroll = new ScrollViewer
        {
            Content = list,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            Margin = new Thickness(0, 0, -8, 0)
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var footer = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
            ColumnSpacing = 8,
            Margin = new Thickness(0, 8, 0, 0)
        };
        _status = new TextBlock
        {
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
            Foreground = ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"))
        };
        footer.Children.Add(_status);

        var resetAll = new Button
        {
            Content = services.Localization.T("L.ShortcutResetAll"),
            MinWidth = 110
        };
        resetAll.Classes.Add("ghost");
        resetAll.Click += (_, _) => ResetAll();
        Grid.SetColumn(resetAll, 1);
        footer.Children.Add(resetAll);

        var done = new Button
        {
            Content = services.Localization.T("L.CloseSettings"),
            MinWidth = 88
        };
        done.Classes.Add("primary");
        done.Click += (_, _) => Close();
        Grid.SetColumn(done, 2);
        footer.Children.Add(done);
        Grid.SetRow(footer, 2);
        root.Children.Add(footer);

        Content = root;
        AddHandler(KeyDownEvent, OnWindowKeyDown, RoutingStrategies.Tunnel);
        Opened += (_, _) => _gestureButtons.Values.FirstOrDefault()?.Focus();
        RefreshRows();
    }

    public static Task ShowAsync(Window owner, AppServices services)
    {
        var window = new ShortcutsWindow(services);
        return window.ShowDialog(owner);
    }

    private void BeginRecording(ShortcutAction action)
    {
        _recordingId = action.Id;
        SetStatus(_services.Localization.T("L.ShortcutRecording"));
        RefreshRows();
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (_recordingId is not { } id)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }

            return;
        }

        e.Handled = true;
        if (e.Key == Key.Escape)
        {
            _recordingId = null;
            SetStatus(string.Empty);
            RefreshRows();
            return;
        }

        if (e.Key is Key.Back or Key.Delete && e.KeyModifiers == KeyModifiers.None)
        {
            SetOverride(id, string.Empty);
            _recordingId = null;
            SetStatus(_services.Localization.T("L.ShortcutCleared"));
            RefreshRows();
            return;
        }

        if (IsModifierKey(e.Key))
        {
            return;
        }

        var gesture = new KeyGesture(e.Key, e.KeyModifiers);
        var action = ShortcutCatalog.Actions.First(candidate => candidate.Id == id);
        var text = gesture.ToString();
        if (!ShortcutCatalog.IsRecordableGesture(gesture))
        {
            SetStatus(_services.Localization.T("L.ShortcutNeedsModifier"), isError: true);
            return;
        }

        if (ShortcutCatalog.IsReserved(text) &&
            !action.DefaultGestures.Any(defaultGesture =>
                ShortcutCatalog.NormalizeGesture(defaultGesture) == ShortcutCatalog.NormalizeGesture(text)))
        {
            SetStatus(_services.Localization.T("L.ShortcutReserved"), isError: true);
            return;
        }

        var conflict = ShortcutCatalog.FindConflict(_services.Settings, action, text);
        if (conflict is not null)
        {
            SetStatus(
                _services.Localization.Format("L.ShortcutConflict", _services.Localization.T(conflict.NameKey)),
                isError: true);
            return;
        }

        var isDefault = action.DefaultGestures.Any(defaultGesture =>
            ShortcutCatalog.NormalizeGesture(defaultGesture) == ShortcutCatalog.NormalizeGesture(text));
        SetOverride(id, isDefault ? null : text);
        _recordingId = null;
        SetStatus(_services.Localization.T("L.ShortcutSaved"));
        RefreshRows();
    }

    private void SetOverride(string actionId, string? gesture)
    {
        if (gesture is null)
        {
            _services.Settings.ShortcutOverrides.Remove(actionId);
        }
        else
        {
            _services.Settings.ShortcutOverrides[actionId] = gesture;
        }

        _services.SaveSettings();
    }

    private void ResetAction(ShortcutAction action)
    {
        _recordingId = null;
        SetOverride(action.Id, null);
        SetStatus(_services.Localization.T("L.ShortcutReset"));
        RefreshRows();
    }

    private void ResetAll()
    {
        _recordingId = null;
        _services.Settings.ShortcutOverrides.Clear();
        _services.SaveSettings();
        SetStatus(_services.Localization.T("L.ShortcutReset"));
        RefreshRows();
    }

    private void RefreshRows()
    {
        var settings = _services.Settings;
        var loc = _services.Localization;
        foreach (var action in ShortcutCatalog.Actions)
        {
            var recording = _recordingId == action.Id;
            var gesture = ShortcutCatalog.EffectiveGesture(settings, action);
            _gestureButtons[action.Id].Content = new TextBlock
            {
                Text = recording
                    ? loc.T("L.ShortcutRecording")
                    : gesture.Length == 0 ? loc.T("L.ShortcutUnbound") : gesture,
                FontFamily = ThemeResources.Font("MonoFont", FontFamily.Default),
                FontSize = 12.5,
                TextDecorations = recording ? TextDecorations.Underline : null
            };
            _resetButtons[action.Id].IsVisible = ShortcutCatalog.IsOverridden(settings, action.Id);
        }
    }

    private void SetStatus(string text, bool isError = false)
    {
        _status.Text = text;
        _status.Foreground = isError
            ? ThemeResources.Brush("Caution", Color.Parse("#C24135"))
            : ThemeResources.Brush("InkSecondary", Color.Parse("#5D6F87"));
    }

    private static bool IsModifierKey(Key key) => key is
        Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or
        Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;
}
