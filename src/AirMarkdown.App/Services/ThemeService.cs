using Avalonia;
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

    public void ApplyToApplication()
    {
        if (Application.Current is not { } application)
        {
            return;
        }

        application.RequestedThemeVariant = Mode == DarkMode ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    public void Dispose()
    {
        // No platform subscription to release; kept for AppServices.Dispose symmetry.
    }
}
