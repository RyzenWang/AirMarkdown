using Avalonia;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;

namespace AirMarkdown.App.Services;

/// <summary>
/// Resolves themed brushes for controls built in code, where a local DynamicResource
/// binding needs a little help.
/// </summary>
public static class ThemeResources
{
    public static void SetDynamic(AvaloniaObject target, AvaloniaProperty property, string key) =>
        target.Bind(property, new DynamicResourceExtension(key));

    public static IBrush Brush(string key, Color fallback)
    {
        if (Application.Current is { } application &&
            application.Resources.TryGetResource(key, application.ActualThemeVariant, out var value) &&
            value is IBrush brush)
        {
            return brush;
        }

        return new SolidColorBrush(fallback);
    }

    public static Color Color(string key, Color fallback)
    {
        if (Application.Current is { } application &&
            application.Resources.TryGetResource(key, application.ActualThemeVariant, out var value))
        {
            if (value is Color color)
            {
                return color;
            }

            if (value is SolidColorBrush brush)
            {
                return brush.Color;
            }
        }

        return fallback;
    }

    public static Geometry? Geometry(string key)
    {
        if (Application.Current is { } application &&
            application.Resources.TryGetResource(key, application.ActualThemeVariant, out var value))
        {
            return value as Geometry;
        }

        return null;
    }

    public static double Double(string key, double fallback)
    {
        if (Application.Current is { } application &&
            application.Resources.TryGetResource(key, application.ActualThemeVariant, out var value) &&
            value is double number)
        {
            return number;
        }

        return fallback;
    }

    public static FontFamily Font(string key, FontFamily fallback)
    {
        if (Application.Current is { } application &&
            application.Resources.TryGetResource(key, application.ActualThemeVariant, out var value) &&
            value is FontFamily family)
        {
            return family;
        }

        return fallback;
    }
}
