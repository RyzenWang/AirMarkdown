using System.Net.Http;
using Avalonia.Media.Imaging;

namespace AirMarkdown.App.Services;

/// <summary>
/// Downloads and decodes remote images for the preview. Decoded bitmaps live in a bounded
/// LRU cache and are handed out as leases so eviction can release the native bitmap only
/// after the controls that display it detach. Failed downloads are not cached, so a later
/// retry can try again. This is the only network code in the app.
/// </summary>
public sealed class RemoteImageLoader : IDisposable
{
    private const int MaxBytes = 24 * 1024 * 1024;
    private const int DefaultMaxEntries = 64;
    private const long DefaultMaxTotalBytes = 128L * 1024 * 1024;
    private static readonly HttpClient Client = CreateClient();

    private readonly object _gate = new();
    private readonly Dictionary<string, CacheEntry> _cache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, PendingDownload> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly int _maxEntries;
    private readonly long _maxTotalBytes;
    private long _clock;
    private long _totalBytes;
    private bool _disposed;

    public RemoteImageLoader() : this(DefaultMaxEntries, DefaultMaxTotalBytes)
    {
    }

    internal RemoteImageLoader(int maxEntries, long maxTotalBytes)
    {
        _maxEntries = Math.Max(1, maxEntries);
        _maxTotalBytes = Math.Max(1, maxTotalBytes);
    }

    /// <summary>Tests set this to false so they never touch the network.</summary>
    public bool Enabled { get; set; } = true;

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

    internal long CachedBytesForTest
    {
        get
        {
            lock (_gate)
            {
                return _totalBytes;
            }
        }
    }

    public async Task<BitmapLease?> AcquireAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Enabled || !IsHttpUrl(url))
        {
            return null;
        }

        PendingDownload pending;
        lock (_gate)
        {
            if (_disposed)
            {
                return null;
            }

            if (_cache.TryGetValue(url, out var cached) && cached.Bitmap is not null)
            {
                cached.RefCount++;
                cached.LastUsed = ++_clock;
                return CreateLease(cached);
            }

            if (!_pending.TryGetValue(url, out pending!))
            {
                pending = new PendingDownload(DownloadAsync(url));
                _pending[url] = pending;
            }

            pending.Waiters++;
        }

        DownloadedImage? downloaded;
        try
        {
            downloaded = await pending.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Cancelling one waiter must not evict the shared download or cache entry. If
            // nobody else wants the result, dispose it once the download finishes.
            bool orphan;
            lock (_gate)
            {
                pending.Waiters--;
                orphan = pending.Waiters == 0;
            }

            if (orphan)
            {
                _ = DiscardWhenDoneAsync(url, pending);
            }

            return null;
        }
        catch
        {
            downloaded = null;
        }

        if (downloaded is null)
        {
            lock (_gate)
            {
                pending.Waiters--;
                if (_pending.TryGetValue(url, out var current) && ReferenceEquals(current, pending))
                {
                    _pending.Remove(url);
                }
            }

            return null;
        }

        Bitmap? evictedBitmap = null;
        BitmapLease? lease = null;
        lock (_gate)
        {
            pending.Waiters--;
            if (_pending.TryGetValue(url, out var current) && ReferenceEquals(current, pending))
            {
                _pending.Remove(url);
            }

            if (_disposed)
            {
                downloaded.Bitmap.Dispose();
                return null;
            }

            if (_cache.TryGetValue(url, out var existing) && existing.Bitmap is not null)
            {
                // Another waiter on the same download already inserted it.
                if (!ReferenceEquals(existing.Bitmap, downloaded.Bitmap))
                {
                    downloaded.Bitmap.Dispose();
                }

                existing.RefCount++;
                existing.LastUsed = ++_clock;
                lease = CreateLease(existing);
            }
            else
            {
                var entry = new CacheEntry(url, downloaded.Bitmap, downloaded.SizeBytes)
                {
                    RefCount = 1,
                    LastUsed = ++_clock
                };
                _cache[url] = entry;
                _totalBytes += entry.SizeBytes;
                lease = CreateLease(entry);
                evictedBitmap = EvictLocked();
            }
        }

        evictedBitmap?.Dispose();
        return lease;
    }

    private async Task DiscardWhenDoneAsync(string url, PendingDownload pending)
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
            if (_pending.TryGetValue(url, out var current) &&
                ReferenceEquals(current, pending) &&
                pending.Waiters == 0)
            {
                _pending.Remove(url);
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

    /// <summary>Evicts from the cache while keeping the returned bitmap out of the lock.</summary>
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

            _cache.Remove(oldest.Url);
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

    private static async Task<DownloadedImage?> DownloadAsync(string url)
    {
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            using var response = await Client
                .GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            if (response.Content.Headers.ContentLength is > MaxBytes)
            {
                return null;
            }

            await using var stream = await response.Content
                .ReadAsStreamAsync(timeout.Token)
                .ConfigureAwait(false);
            using var memory = new MemoryStream();
            var buffer = new byte[64 * 1024];
            var total = 0;
            while (true)
            {
                var read = await stream.ReadAsync(buffer, timeout.Token).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                total += read;
                if (total > MaxBytes)
                {
                    return null;
                }

                memory.Write(buffer, 0, read);
            }

            memory.Position = 0;
            return new DownloadedImage(new Bitmap(memory), total);
        }
        catch
        {
            return null;
        }
    }

    private static bool IsHttpUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        uri.Scheme is "http" or "https";

    private static HttpClient CreateClient()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = System.Net.DecompressionMethods.GZip | System.Net.DecompressionMethods.Deflate,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5)
        };
        var client = new HttpClient(handler)
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "AirMarkdown/" + (AppServices.Version.Split('.') is { Length: >= 2 } parts
                ? parts[0] + "." + parts[1]
                : AppServices.Version) + " (+https://github.com/RyzenWang/AirMarkdown)");
        return client;
    }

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

    private sealed class PendingDownload(Task<DownloadedImage?> task)
    {
        public Task<DownloadedImage?> Task { get; } = task;
        public int Waiters { get; set; }
    }

    private sealed class CacheEntry(string url, Bitmap bitmap, long sizeBytes)
    {
        public string Url { get; } = url;
        public Bitmap? Bitmap { get; set; } = bitmap;
        public long SizeBytes { get; } = sizeBytes;
        public int RefCount { get; set; }
        public long LastUsed { get; set; }
        public bool Evicted { get; set; }
    }

    private sealed record DownloadedImage(Bitmap Bitmap, long SizeBytes);
}
