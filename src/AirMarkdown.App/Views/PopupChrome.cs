using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;

namespace AirMarkdown.App.Views;

/// <summary>
/// Native popup roots default to an opaque white background. Our popup content paints its
/// own rounded surface, so the host must be transparent for the window behind to show through.
/// </summary>
internal static class PopupChrome
{
    internal static void ApplyToNativePopup(Popup popup)
    {
        if (popup.Child is { } child && TopLevel.GetTopLevel(child) is PopupRoot root)
        {
            Apply(root);
        }
    }

    internal static void Apply(TopLevel topLevel)
    {
        topLevel.Background = Brushes.Transparent;
        topLevel.TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
    }
}
