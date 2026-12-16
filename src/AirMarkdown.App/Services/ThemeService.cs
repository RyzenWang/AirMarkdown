using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace AirMarkdown.App.Services;

/// <summary>Owns light / dark. Switching never restarts a window; there is no follow-system mode.</summary>
public sealed class ThemeService : IDisposable
{
    public const string LightMode = "Light";
    public const string DarkMode = "Dark";

    public ThemeService(string? initialMode = null)
    {
        Mode = Normalize(initialMode);
        IsDark = Mode == DarkMode;
        ApplyToApplication();
    }

    public string Mode { get; private set; }

    public bool IsDark { get; private set; }

    public bool HighContrast { get; private set; }

    public event EventHandler? Changed;

    public static string Normalize(string? mode) =>
        string.Equals(mode, DarkMode, StringComparison.OrdinalIgnoreCase) ? DarkMode : LightMode;

    public void AttachToApplication() => ApplyToApplication();

    public void Set(string mode)
    {
        Mode = Normalize(mode);
        IsDark = Mode == DarkMode;
        ApplyToApplication();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetHighContrast(bool enabled)
    {
        if (HighContrast == enabled)
        {
            return;
        }

        HighContrast = enabled;
        ApplyToApplication();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ApplyToApplication()
    {
        if (Application.Current is not { } application)
        {
            return;
        }

        application.RequestedThemeVariant = Mode == DarkMode ? ThemeVariant.Dark : ThemeVariant.Light;
        ApplyHighContrastOverrides(application);
    }

    private static readonly string[] HighContrastKeys =
    [
        "Paper", "PaperDeep", "Surface", "SurfaceAlt", "SurfaceHover", "SurfacePressed",
        "Border", "BorderStrong", "Ink", "InkSecondary", "InkTertiary", "Coral",
        "CoralHover", "CoralSoft", "OnCoral", "Teal", "Caution", "Danger",
        "EditorBackground", "PreviewBackground", "Selection", "FocusRing", "AppBackground"
    ];

    private static readonly (string Key, string Value)[] LightHighContrast =
    [
        ("Paper", "#FFFFFF"), ("PaperDeep", "#F4F4F4"), ("Surface", "#FFFFFF"),
        ("SurfaceAlt", "#F5F5F5"), ("SurfaceHover", "#E8E8E8"), ("SurfacePressed", "#DADADA"),
        ("Border", "#6B7280"), ("BorderStrong", "#111827"), ("Ink", "#000000"),
        ("InkSecondary", "#1F2937"), ("InkTertiary", "#374151"), ("Coral", "#0047CC"),
        ("CoralHover", "#003BA6"), ("CoralSoft", "#E7F0FF"), ("OnCoral", "#FFFFFF"),
        ("Teal", "#005F73"), ("Caution", "#7A4B00"), ("Danger", "#B00020"),
        ("EditorBackground", "#FFFFFF"), ("PreviewBackground", "#FFFFFF"),
        ("Selection", "#6647A3FF"), ("FocusRing", "#0047CC"), ("AppBackground", "#FFFFFF")
    ];

    private static readonly (string Key, string Value)[] DarkHighContrast =
    [
        ("Paper", "#000000"), ("PaperDeep", "#000000"), ("Surface", "#050505"),
        ("SurfaceAlt", "#101010"), ("SurfaceHover", "#1F1F1F"), ("SurfacePressed", "#303030"),
        ("Border", "#A1A1AA"), ("BorderStrong", "#FFFFFF"), ("Ink", "#FFFFFF"),
        ("InkSecondary", "#F3F4F6"), ("InkTertiary", "#D1D5DB"), ("Coral", "#7CB7FF"),
        ("CoralHover", "#A6CBFF"), ("CoralSoft", "#0B2B57"), ("OnCoral", "#000000"),
        ("Teal", "#5EEAD4"), ("Caution", "#FDE68A"), ("Danger", "#FFB4AB"),
        ("EditorBackground", "#000000"), ("PreviewBackground", "#000000"),
        ("Selection", "#887CB7FF"), ("FocusRing", "#7CB7FF"), ("AppBackground", "#000000")
    ];

    private void ApplyHighContrastOverrides(Application application)
    {
        foreach (var key in HighContrastKeys)
        {
            application.Resources.Remove(key);
        }

        if (!HighContrast)
        {
            return;
        }

        foreach (var (key, value) in IsDark ? DarkHighContrast : LightHighContrast)
        {
            application.Resources[key] = new SolidColorBrush(Color.Parse(value));
        }
    }

    public void Dispose()
    {
        if (HighContrast && Application.Current is { } application)
        {
            foreach (var key in HighContrastKeys)
            {
                application.Resources.Remove(key);
            }
        }

        // No platform subscription to release; kept for AppServices.Dispose symmetry.
    }
}
