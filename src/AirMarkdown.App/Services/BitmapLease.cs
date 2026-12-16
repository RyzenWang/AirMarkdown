using Avalonia.Media.Imaging;

namespace AirMarkdown.App.Services;

/// <summary>
/// A borrowed reference to a cached bitmap. Disposing the lease returns it to the cache;
/// the cache disposes the bitmap once it has been evicted and no lease points at it.
/// </summary>
public sealed class BitmapLease : IDisposable
{
    private Action? _release;

    internal BitmapLease(Bitmap bitmap, Action release)
    {
        Bitmap = bitmap;
        _release = release;
    }

    public Bitmap Bitmap { get; }

    public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
}
