using System.Collections.Concurrent;
using System.Net.Http;
using Avalonia.Media.Imaging;

namespace AirMarkdown.App.Services;

/// <summary>
/// Downloads and decodes remote images for the preview. Results are cached in memory by
/// URL; a failed download is evicted so a later retry can try again. This is the only
/// network code in the app.
/// </summary>
public sealed class RemoteImageLoader : IDisposable
{
    private const int MaxBytes = 24 * 1024 * 1024;
    private static readonly HttpClient Client = CreateClient();
    private readonly ConcurrentDictionary<string, Task<Bitmap?>> _cache = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;

    /// <summary>Tests set this to false so they never touch the network.</summary>
    public bool Enabled { get; set; } = true;

    public async Task<Bitmap?> LoadAsync(string url, CancellationToken cancellationToken = default)
    {
        if (_disposed || !Enabled || !IsHttpUrl(url))
        {
            return null;
        }

        var task = _cache.GetOrAdd(url, static value => DownloadAsync(value));
        try
        {
            var bitmap = await task.WaitAsync(cancellationToken).ConfigureAwait(false);
            if (bitmap is null)
            {
                _cache.TryRemove(url, out _);
            }

            return bitmap;
        }
        catch
        {
            _cache.TryRemove(url, out _);
            return null;
        }
    }

    private static async Task<Bitmap?> DownloadAsync(string url)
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
            return new Bitmap(memory);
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
        client.DefaultRequestHeaders.UserAgent.ParseAdd("AirMarkdown/0.1 (+https://github.com/RyzenWang/AirMarkdown)");
        return client;
    }

    public void Dispose()
    {
        _disposed = true;
        _cache.Clear();
    }
}
