using Avalonia;
using Avalonia.Platform;
using Avalonia.Styling;

namespace AirMarkdown.App.Services;

/// <summary>Owns light / dark / follow-system. Switching never restarts a window.</summary>
public sealed class ThemeService : IDisposable
{
    public const string SystemMode = "System";
    public const string LightMode = "Light";
    public const string DarkMode = "Dark";

    private bool _subscribed;
    private bool _disposed;

    public ThemeService(string? initialMode = null)
    {
        Mode = Normalize(initialMode);
        IsDark = ResolveIsDark(Mode);
        ApplyToApplication();
    }

    public string Mode { get; private set; }

    public bool IsDark { get; private set; }

    public bool IsSystem => string.Equals(Mode, SystemMode, StringComparison.Ordinal);

    public event EventHandler? Changed;

    public static string Normalize(string? mode) => mode switch
    {
        LightMode => LightMode,
        DarkMode => DarkMode,
        _ => SystemMode
    };

    public void AttachToApplication()
    {
        ApplyToApplication();
        if (_subscribed || Application.Current?.PlatformSettings is not { } settings)
        {
            return;
        }

        settings.ColorValuesChanged += OnPlatformColorValuesChanged;
        _subscribed = true;
    }

    public void Set(string mode)
    {
        Mode = Normalize(mode);
        IsDark = ResolveIsDark(Mode);
        ApplyToApplication();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void ApplyToApplication()
    {
        if (Application.Current is not { } application)
        {
            return;
        }

        application.RequestedThemeVariant = Mode switch
        {
            LightMode => ThemeVariant.Light,
            DarkMode => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }

    private void OnPlatformColorValuesChanged(object? sender, PlatformColorValues e)
    {
        if (!IsSystem)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            IsDark = e.ThemeVariant == PlatformThemeVariant.Dark;
            Changed?.Invoke(this, EventArgs.Empty);
        });
    }

    private static bool ResolveIsDark(string mode) => mode switch
    {
        DarkMode => true,
        LightMode => false,
        _ => SystemIsDark()
    };

    private static bool SystemIsDark()
    {
        try
        {
            return Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark;
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_subscribed && Application.Current?.PlatformSettings is { } settings)
        {
            settings.ColorValuesChanged -= OnPlatformColorValuesChanged;
        }
    }
}
