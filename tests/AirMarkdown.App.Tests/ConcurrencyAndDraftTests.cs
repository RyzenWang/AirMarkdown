using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AirMarkdown.App.Services;
using AirMarkdown.App.Views;
using AirMarkdown.Core.Documents;

namespace AirMarkdown.App.Tests;

public sealed class ConcurrencyAndDraftTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public ConcurrencyAndDraftTests() => Directory.CreateDirectory(_root);

    private (MainWindow Window, AppServices Services) CreateWindow()
    {
        var services = new AppServices(Path.Combine(_root, "settings"), Path.Combine(_root, "drafts"));
        var window = new MainWindow(services, CommandLineOptions.Parse([]))
        {
            Width = 1000,
            Height = 700
        };

        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, services);
    }

    private string WriteFile(string name, string text)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllText(path, text);
        return path;
    }

    [AvaloniaFact]
    public async Task TypingDuringParseInvalidatesTheStaleResult()
    {
        var first = WriteFile("first.md", "# First\n");
        var (window, services) = CreateWindow();
        await window.OpenFileForTestAsync(first);

        var started = new ManualResetEventSlim(false);
        var release = new ManualResetEventSlim(false);
        var calls = 0;
        var parser = services.Parser;
        window.ParseHookForTest = (text, token) =>
        {
            if (Interlocked.Increment(ref calls) == 1)
            {
                started.Set();
                release.Wait(TimeSpan.FromSeconds(10));
            }

            return parser.Parse(text, token);
        };

        window.EditorForTest.Text = "# First edit\n";
        var staleParse = window.ParseAndRenderForTestAsync();
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));

        // Type while the first parse is still running. Its result must not be applied or
        // clear the dirty flag, otherwise the preview would stay on stale blocks.
        window.EditorForTest.Text = "# Second edit\n";
        release.Set();
        await staleParse;

        Assert.True(window.PreviewDirtyForTest);
        Assert.NotEqual("First edit", window.ParsedDocumentForTest.Outline.FirstOrDefault()?.Text);

        await window.ParseAndRenderForTestAsync();
        Assert.False(window.PreviewDirtyForTest);
        Assert.Equal("Second edit", window.ParsedDocumentForTest.Outline
            .FirstOrDefault(item => item.Level == 1)?.Text);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task DraftsCoverBackgroundTabsAndSkipUnchangedBuffers()
    {
        var one = WriteFile("one.md", "# One\n");
        var two = WriteFile("two.md", "# Two\n");
        var (window, services) = CreateWindow();

        await window.OpenFileForTestAsync(one);
        window.EditorForTest.Text = "# One dirty\n";
        Dispatcher.UIThread.RunJobs();

        await window.OpenFileForTestAsync(two);
        window.EditorForTest.Text = "# Two dirty\n";
        Dispatcher.UIThread.RunJobs();

        await window.SaveDraftForTestAsync();
        var drafts = services.Drafts.List();
        Assert.Contains(drafts, draft => string.Equals(draft.OriginalPath, one, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(drafts, draft => string.Equals(draft.OriginalPath, two, StringComparison.OrdinalIgnoreCase));

        var stamp = drafts.First(draft => string.Equals(draft.OriginalPath, one, StringComparison.OrdinalIgnoreCase)).SavedAtUtc;
        await Task.Delay(30);
        await window.SaveDraftForTestAsync();
        var unchanged = services.Drafts.List()
            .First(draft => string.Equals(draft.OriginalPath, one, StringComparison.OrdinalIgnoreCase));
        Assert.Equal(stamp, unchanged.SavedAtUtc);

        window.Close();
        services.Dispose();
    }

    [AvaloniaFact]
    public async Task LocalImageLoaderEvictsLeastRecentlyUsedAndDefersDisposal()
    {
        var loader = new LocalImageLoader(maxEntries: 2, maxTotalBytes: 10_000_000);
        var paths = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            var path = Path.Combine(_root, $"img{i}.png");
            using var bitmap = new SkiaSharp.SKBitmap(4, 4);
            using var canvas = new SkiaSharp.SKCanvas(bitmap);
            canvas.Clear(new SkiaSharp.SKColor(0x2E, 0x6F, 0x63));
            using var encoded = bitmap.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
            await File.WriteAllBytesAsync(path, encoded.ToArray());
            paths.Add(path);
        }

        var first = await loader.AcquireAsync(paths[0]);
        Assert.NotNull(first);
        var second = await loader.AcquireAsync(paths[1]);
        Assert.NotNull(second);
        var cached = await loader.AcquireAsync(paths[0]);
        Assert.NotNull(cached);
        cached!.Dispose();

        var third = await loader.AcquireAsync(paths[2]);
        Assert.NotNull(third);
        Assert.Equal(2, loader.CachedCountForTest);

        // The evicted entry still serves its outstanding lease until it is released.
        Assert.NotNull(first!.Bitmap);
        first.Dispose();
        second!.Dispose();
        third!.Dispose();

        var reloaded = await loader.AcquireAsync(paths[2]);
        Assert.NotNull(reloaded);
        reloaded!.Dispose();
        loader.Dispose();
        loader.Dispose();
    }

    [AvaloniaFact]
    public async Task RemoteImageLoaderEvictsBeyondCapacity()
    {
        using var pngSource = new SkiaSharp.SKBitmap(4, 4);
        using (var canvas = new SkiaSharp.SKCanvas(pngSource))
        {
            canvas.Clear(new SkiaSharp.SKColor(0x2E, 0x6F, 0x63));
        }

        using var encoded = pngSource.Encode(SkiaSharp.SKEncodedImageFormat.Png, 100);
        var png = encoded.ToArray();
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        var server = Task.Run(async () =>
        {
            for (var i = 0; i < 3; i++)
            {
                try
                {
                    using var client = await listener.AcceptTcpClientAsync();
                    await using var stream = client.GetStream();
                    var request = new byte[1024];
                    await stream.ReadAtLeastAsync(request, 1, throwOnEndOfStream: false);
                    var header = System.Text.Encoding.ASCII.GetBytes(
                        $"HTTP/1.1 200 OK\r\nContent-Type: image/png\r\nContent-Length: {png.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(header);
                    await stream.WriteAsync(png);
                }
                catch
                {
                    // Assertions below report the failure.
                }
            }
        });

        var loader = new RemoteImageLoader(maxEntries: 2, maxTotalBytes: 10_000_000);
        var leases = new List<BitmapLease>();
        for (var i = 0; i < 3; i++)
        {
            var lease = await loader.AcquireAsync($"http://127.0.0.1:{port}/image{i}.png");
            Assert.NotNull(lease);
            leases.Add(lease!);
        }

        Assert.Equal(2, loader.CachedCountForTest);
        foreach (var lease in leases)
        {
            Assert.NotNull(lease.Bitmap);
            lease.Dispose();
        }

        var again = await loader.AcquireAsync($"http://127.0.0.1:{port}/image2.png");
        Assert.NotNull(again);
        again!.Dispose();
        loader.Dispose();
        listener.Stop();
        await server;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Best-effort cleanup.
        }
    }
}
