using Avalonia.Media.Imaging;

namespace AirMarkdown.App.Services;

/// <summary>
/// Decodes local preview images off the UI thread and keeps the results in a bounded LRU
/// cache. Controls borrow bitmaps through leases, so scrolling a long document or rebuilding
/// the preview does not repeatedly decode the same file and evicted bitmaps are released
/// only after their controls detach.
/// </summary>
public sealed class LocalImageLoader : IDisposable
{
    private const int DefaultMaxEntries = 64;
    private const long DefaultMaxTotalBytes = 128L * 1024 * 1024;

    private readonly object _gate = new();
    private readonly Dictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PendingLoad> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _maxEntries;
    private readonly long _maxTotalBytes;
    private long _clock;
    private long _totalBytes;
    private bool _disposed;

    public LocalImageLoader() : this(DefaultMaxEntries, DefaultMaxTotalBytes)
    {
    }

    internal LocalImageLoader(int maxEntries, long maxTotalBytes)
    {
        _maxEntries = Math.Max(1, maxEntries);
        _maxTotalBytes = Math.Max(1, maxTotalBytes);
    }

    internal int CachedCountForTest
    {
        get
        {
            lock (_gate)
            {
                return _cache.Count;
            }
        }
    }

    public async Task<BitmapLease?> AcquireAsync(string path, int decodeWidth = 0, CancellationToken cancellationToken = default)
    {
        var key = (decodeWidth > 0 ? decodeWidth + "|" : "0|") + path;
        PendingLoad pending;
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            if (_cache.TryGetValue(key, out var cached) && cached.Bitmap is not null)
            {
                cached.RefCount++;
                cached.LastUsed = ++_clock;
                return CreateLease(cached);
            }

            if (!_pending.TryGetValue(key, out pending!))
            {
                pending = new PendingLoad(LoadAsync(path, decodeWidth));
                _pending[key] = pending;
            }

            pending.Waiters++;
        }

        DownloadedImage? loaded;
        try
        {
            loaded = await pending.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            bool orphan;
            lock (_gate)
            {
                pending.Waiters--;
                orphan = pending.Waiters == 0;
            }

            if (orphan)
            {
                _ = DiscardWhenDoneAsync(key, pending);
            }

            return null;
        }
        catch
        {
            loaded = null;
        }

        if (loaded is null)
        {
            lock (_gate)
            {
                pending.Waiters--;
                if (_pending.TryGetValue(key, out var current) && ReferenceEquals(current, pending))
                {
                    _pending.Remove(key);
                }
            }

            return null;
        }

        Bitmap? evicted = null;
        BitmapLease? lease = null;
        lock (_gate)
        {
            pending.Waiters--;
            if (_pending.TryGetValue(key, out var current) && ReferenceEquals(current, pending))
            {
                _pending.Remove(key);
            }

            if (_disposed)
            {
                loaded.Bitmap.Dispose();
                return null;
            }

            if (_cache.TryGetValue(key, out var existing) && existing.Bitmap is not null)
            {
                if (!ReferenceEquals(existing.Bitmap, loaded.Bitmap))
                {
                    loaded.Bitmap.Dispose();
                }

                existing.RefCount++;
                existing.LastUsed = ++_clock;
                lease = CreateLease(existing);
            }
            else
            {
                var entry = new CacheEntry(key, loaded.Bitmap, loaded.SizeBytes)
                {
                    RefCount = 1,
                    LastUsed = ++_clock
                };
                _cache[key] = entry;
                _totalBytes += entry.SizeBytes;
                lease = CreateLease(entry);
                evicted = EvictLocked();
            }
        }

        evicted?.Dispose();
        return lease;
    }

    private async Task DiscardWhenDoneAsync(string key, PendingLoad pending)
    {
        DownloadedImage? result;
        try
        {
            result = await pending.Task.ConfigureAwait(false);
        }
        catch
        {
            result = null;
        }

        var dispose = false;
        lock (_gate)
        {
            if (_pending.TryGetValue(key, out var current) &&
                ReferenceEquals(current, pending) &&
                pending.Waiters == 0)
            {
                _pending.Remove(key);
                dispose = result is not null;
            }
        }

        if (dispose)
        {
            result!.Bitmap.Dispose();
        }
    }

    private BitmapLease CreateLease(CacheEntry entry) =>
        new(entry.Bitmap!, () => Release(entry));

    private void Release(CacheEntry entry)
    {
        lock (_gate)
        {
            if (entry.RefCount > 0)
            {
                entry.RefCount--;
            }

            if (entry.RefCount == 0 && entry.Evicted && entry.Bitmap is not null)
            {
                entry.Bitmap.Dispose();
                entry.Bitmap = null;
            }
        }
    }

    private Bitmap? EvictLocked()
    {
        Bitmap? toDispose = null;
        while ((_cache.Count > _maxEntries || _totalBytes > _maxTotalBytes) && _cache.Count > 0)
        {
            CacheEntry? oldest = null;
            foreach (var entry in _cache.Values)
            {
                if (oldest is null || entry.LastUsed < oldest.LastUsed)
                {
                    oldest = entry;
                }
            }

            if (oldest is null)
            {
                break;
            }

            _cache.Remove(oldest.Key);
            _totalBytes -= oldest.SizeBytes;
            oldest.Evicted = true;
            if (oldest.RefCount == 0)
            {
                toDispose ??= oldest.Bitmap;
                oldest.Bitmap = null;
            }
        }

        return toDispose;
    }

    private static Task<DownloadedImage?> LoadAsync(string path, int decodeWidth) => Task.Run(() =>
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return null;
            }

            using var stream = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                bufferSize: 64 * 1024,
                FileOptions.SequentialScan);
            var bitmap = decodeWidth > 0
                ? Bitmap.DecodeToWidth(stream, decodeWidth, BitmapInterpolationMode.MediumQuality)
                : new Bitmap(stream);
            return new DownloadedImage(bitmap, info.Length);
        }
        catch
        {
            return null;
        }
    });

    public void Dispose()
    {
        var toDispose = new List<Bitmap>();
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            foreach (var entry in _cache.Values)
            {
                entry.Evicted = true;
                if (entry.RefCount == 0 && entry.Bitmap is not null)
                {
                    toDispose.Add(entry.Bitmap);
                    entry.Bitmap = null;
                }
            }

            _cache.Clear();
            _totalBytes = 0;
        }

        foreach (var bitmap in toDispose)
        {
            bitmap.Dispose();
        }
    }

    private sealed class PendingLoad(Task<DownloadedImage?> task)
    {
        public Task<DownloadedImage?> Task { get; } = task;
        public int Waiters { get; set; }
    }

    private sealed class CacheEntry(string key, Bitmap bitmap, long sizeBytes)
    {
        public string Key { get; } = key;
        public Bitmap? Bitmap { get; set; } = bitmap;
        public long SizeBytes { get; } = sizeBytes;
        public int RefCount { get; set; }
        public long LastUsed { get; set; }
        public bool Evicted { get; set; }
    }

    private sealed record DownloadedImage(Bitmap Bitmap, long SizeBytes);
}
