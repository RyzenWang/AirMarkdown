using AirMarkdown.Core.Files;
using Xunit;

namespace AirMarkdown.Core.Tests;

public sealed class FileChangeWatcherTests : IDisposable
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(80);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "AirMarkdownTests", Guid.NewGuid().ToString("N"));

    public FileChangeWatcherTests() => Directory.CreateDirectory(_root);

    [Fact]
    public void FileWriteRaisesOneDebouncedEvent()
    {
        var path = Path.Combine(_root, "doc.md");
        File.WriteAllText(path, "one");

        using var watcher = new FileChangeWatcher(Debounce);
        var hits = 0;
        using var signal = new ManualResetEventSlim(false);
        watcher.FileChanged += changed =>
        {
            if (string.Equals(changed, Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase))
            {
                Interlocked.Increment(ref hits);
                signal.Set();
            }
        };

        watcher.WatchFile(path);
        Assert.True(watcher.IsWatchingFile);
        Assert.Equal(Path.GetFullPath(path), watcher.WatchedFile);

        File.WriteAllText(path, "two");
        Assert.True(signal.Wait(Wait), "the watcher never reported the write");

        // A burst of events (temp file, rename, write) must arrive as a single notification.
        Thread.Sleep(Debounce * 3);
        Assert.Equal(1, Volatile.Read(ref hits));
    }

    [Fact]
    public void FolderChangeRaisesEvent()
    {
        using var watcher = new FileChangeWatcher(Debounce);
        using var signal = new ManualResetEventSlim(false);
        watcher.FolderChanged += folder =>
        {
            if (string.Equals(folder, Path.GetFullPath(_root), StringComparison.OrdinalIgnoreCase))
            {
                signal.Set();
            }
        };

        watcher.WatchFolder(_root);
        Assert.True(watcher.IsWatchingFolder);

        File.WriteAllText(Path.Combine(_root, "new.md"), "hello");
        Assert.True(signal.Wait(Wait), "the folder watcher never reported the new file");
    }

    [Fact]
    public void FolderChangeRaisedForNestedFile()
    {
        var nested = Path.Combine(_root, "notes");
        Directory.CreateDirectory(nested);
        using var watcher = new FileChangeWatcher(Debounce);
        using var signal = new ManualResetEventSlim(false);
        watcher.FolderChanged += folder =>
        {
            if (string.Equals(folder, Path.GetFullPath(_root), StringComparison.OrdinalIgnoreCase))
            {
                signal.Set();
            }
        };

        watcher.WatchFolder(_root);
        File.WriteAllText(Path.Combine(nested, "deep.md"), "hello");
        Assert.True(signal.Wait(Wait), "the folder watcher did not report a nested file");
    }

    [Fact]
    public void WatchingAnotherFileReleasesThePreviousOne()
    {
        var first = Path.Combine(_root, "first.md");
        var second = Path.Combine(_root, "second.md");
        File.WriteAllText(first, "a");
        File.WriteAllText(second, "b");

        using var watcher = new FileChangeWatcher(Debounce);
        var reported = new List<string>();
        using var signal = new ManualResetEventSlim(false);
        watcher.FileChanged += path =>
        {
            lock (reported)
            {
                reported.Add(path);
            }

            signal.Set();
        };

        watcher.WatchFile(first);
        watcher.WatchFile(second);
        Assert.Equal(Path.GetFullPath(second), watcher.WatchedFile);

        File.WriteAllText(first, "changed");
        Assert.False(signal.Wait(TimeSpan.FromMilliseconds(500)), "the replaced file must not be reported");

        File.WriteAllText(second, "changed");
        Assert.True(signal.Wait(Wait), "the current file must still be reported");
        lock (reported)
        {
            Assert.Contains(reported, path => string.Equals(path, Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain(reported, path => string.Equals(path, Path.GetFullPath(first), StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public void MissingPathsAreIgnoredInsteadOfThrowing()
    {
        using var watcher = new FileChangeWatcher(Debounce);
        var missingFile = Path.Combine(_root, "nope", "missing.md");
        var missingFolder = Path.Combine(_root, "nope");

        watcher.WatchFile(missingFile);
        watcher.WatchFolder(missingFolder);

        Assert.False(watcher.IsWatchingFile);
        Assert.False(watcher.IsWatchingFolder);

        watcher.WatchFile(null);
        watcher.WatchFolder(null);
        Assert.Null(watcher.WatchedFile);
        Assert.Null(watcher.WatchedFolder);
    }

    [Fact]
    public void DisposeStopsNotifications()
    {
        var path = Path.Combine(_root, "doc.md");
        File.WriteAllText(path, "one");

        var watcher = new FileChangeWatcher(Debounce);
        var hits = 0;
        watcher.FileChanged += _ => Interlocked.Increment(ref hits);
        watcher.WatchFile(path);
        watcher.Dispose();

        File.WriteAllText(path, "two");
        Thread.Sleep(Debounce * 4);
        Assert.Equal(0, Volatile.Read(ref hits));
        Assert.False(watcher.IsWatchingFile);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Best effort.
        }
    }
}
