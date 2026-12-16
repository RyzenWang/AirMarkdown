using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace AirMarkdown.App.Services;

/// <summary>
/// Draws hover hints inside the window instead of using Avalonia's <c>ToolTip</c>. The
/// ToolTip/Popup path throws <c>InvalidCastException</c> while opening under NativeAOT
/// (see the tab close button crash in error.log), so the app keeps a single canvas layer
/// and moves one bubble around it.
/// </summary>
public static class HoverTip
{
    /// <summary>Hint text stored on the owner control; bound through LocalizationService for i18n.</summary>
    public static readonly AttachedProperty<string?> TextProperty =
        AvaloniaProperty.RegisterAttached<Control, string?>("Text", typeof(HoverTip));

    private static readonly ConditionalWeakTable<Control, object> Attached = new();
    private static readonly DispatcherTimer Timer = new() { Interval = TimeSpan.FromMilliseconds(550) };

    private static Canvas? _layer;
    private static Border? _bubble;
    private static TextBlock? _text;
    private static Control? _pending;
    private static Control? _visibleOwner;

    static HoverTip() => Timer.Tick += (_, _) => ShowPending();

    public static void Initialize(Canvas layer, Border bubble, TextBlock text)
    {
        _layer = layer;
        _bubble = bubble;
        _text = text;
        Hide();
    }

    /// <summary>
    /// Stops the shared hover timer and releases the controls of a closed window so a later
    /// window (or shutdown) cannot keep pointing at stale visual-tree objects.
    /// </summary>
    public static void Reset()
    {
        Hide();
        _layer = null;
        _bubble = null;
        _text = null;
    }

    /// <summary>Shows <paramref name="text"/> after the usual hover delay.</summary>
    public static void Attach(Control owner, string? text)
    {
        owner.SetValue(TextProperty, text);
        EnsureHandlers(owner);
    }

    /// <summary>Updates the hint of an already attached control (file name, tab title).</summary>
    public static void SetText(Control owner, string? text) => owner.SetValue(TextProperty, text);

    /// <summary>Binds the hint to a localization key so a language switch refreshes it.</summary>
    public static void Bind(Control owner, string key)
    {
        EnsureHandlers(owner);
        LocalizationService.Bind(owner, TextProperty, key);
    }

    /// <summary>Shows a hint immediately at a point inside <paramref name="owner"/> (link titles).</summary>
    public static void ShowAt(Control owner, string? text, Point anchor)
    {
        if (_layer is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(text) || !owner.IsEffectivelyVisible)
        {
            HideIf(owner);
            return;
        }

        var point = owner.TranslatePoint(anchor, _layer);
        if (point is null)
        {
            return;
        }

        Show(owner, text, point.Value);
    }

    public static void HideIf(Control owner)
    {
        if (ReferenceEquals(_visibleOwner, owner) || ReferenceEquals(_pending, owner))
        {
            Hide();
        }
    }

    public static void Hide()
    {
        Timer.Stop();
        _pending = null;
        _visibleOwner = null;
        if (_bubble is not null)
        {
            _bubble.IsVisible = false;
        }
    }

    private static void EnsureHandlers(Control owner)
    {
        if (Attached.TryGetValue(owner, out _))
        {
            return;
        }

        Attached.Add(owner, new object());
        owner.PointerEntered += (_, _) =>
        {
            _pending = owner;
            Timer.Stop();
            Timer.Start();
        };
        owner.PointerExited += (_, _) =>
        {
            if (ReferenceEquals(_pending, owner))
            {
                _pending = null;
                Timer.Stop();
            }

            HideIf(owner);
        };
        owner.DetachedFromVisualTree += (_, _) => HideIf(owner);
    }

    private static void ShowPending()
    {
        Timer.Stop();
        var owner = _pending;
        _pending = null;
        if (owner is null || !owner.IsEffectivelyVisible)
        {
            return;
        }

        var text = owner.GetValue(TextProperty);
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var anchor = new Point(owner.Bounds.Width / 2, owner.Bounds.Height);
        var layer = _layer;
        if (layer is null)
        {
            return;
        }

        var point = owner.TranslatePoint(anchor, layer);
        if (point is not null)
        {
            Show(owner, text, point.Value);
        }
    }

    private static void Show(Control owner, string text, Point anchor)
    {
        if (_layer is null || _bubble is null || _text is null)
        {
            return;
        }

        _text.Text = text;
        _bubble.IsVisible = true;
        _bubble.Measure(Size.Infinity);

        var size = _bubble.DesiredSize;
        var area = _layer.Bounds;
        var x = Math.Clamp(anchor.X - (size.Width / 2), 4, Math.Max(4, area.Width - size.Width - 4));
        var y = anchor.Y + 8;
        if (y + size.Height > area.Height - 4)
        {
            y = Math.Max(4, anchor.Y - size.Height - 12);
        }

        Canvas.SetLeft(_bubble, x);
        Canvas.SetTop(_bubble, y);
        _visibleOwner = owner;
    }
}
