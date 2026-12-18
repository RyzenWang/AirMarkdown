namespace AirMarkdown.Core.Files;

/// <summary>
/// Watches one document file and one folder, and coalesces bursts of file-system events into
/// a single callback. Saving a file through a temporary file plus a rename produces several
/// events in a row; without the debounce the editor would react to its own writes.
/// Callbacks are raised on a background thread; the UI layer marshals them itself.
/// </summary>
public sealed class FileChangeWatcher : IDisposable
{
    private static readonly TimeSpan DefaultDebounce = TimeSpan.FromMilliseconds(400);

    private readonly TimeSpan _debounce;
    private readonly object _gate = new();
    private FileSystemWatcher? _fileWatcher;
    private FileSystemWatcher? _folderWatcher;
    private Timer? _fileTimer;
    private Timer? _folderTimer;
    private bool _disposed;

    public FileChangeWatcher(TimeSpan? debounce = null)
    {
        _debounce = debounce ?? DefaultDebounce;
    }

    /// <summary>Raised (debounced) when the watched file may have changed on disk.</summary>
    public event Action<string>? FileChanged;

    /// <summary>Raised (debounced) when the contents of the watched folder may have changed.</summary>
    public event Action<string>? FolderChanged;

    public string? WatchedFile { get; private set; }

    public string? WatchedFolder { get; private set; }

    public bool IsWatchingFile => _fileWatcher is not null;

    public bool IsWatchingFolder => _folderWatcher is not null;

    /// <summary>
    /// Starts watching <paramref name="path"/>. Passing null stops watching. A missing or
    /// inaccessible path is ignored: watching is an enhancement, never a failure.
    /// </summary>
    public void WatchFile(string? path)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            StopFileLocked();

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                var full = Path.GetFullPath(path);
                var directory = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                {
                    return;
                }

                var watcher = new FileSystemWatcher(directory, Path.GetFileName(full))
                {
                    NotifyFilter = NotifyFilters.LastWrite |
                                   NotifyFilters.Size |
                                   NotifyFilters.FileName |
                                   NotifyFilters.CreationTime,
                    IncludeSubdirectories = false,
                    EnableRaisingEvents = false
                };

                watcher.Changed += OnFileEvent;
                watcher.Created += OnFileEvent;
                watcher.Deleted += OnFileEvent;
                watcher.Renamed += OnFileEvent;
                watcher.EnableRaisingEvents = true;

                _fileWatcher = watcher;
                WatchedFile = full;
            }
            catch (Exception)
            {
                StopFileLocked();
            }
        }
    }

    /// <summary>
    /// Starts watching a folder and all of its subfolders. Passing null stops watching.
    /// The sidebar can expand nested directories, so a new or renamed file below the
    /// top level still refreshes the tree.
    /// </summary>
    public void WatchFolder(string? path)
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            StopFolderLocked();

            if (string.IsNullOrWhiteSpace(path))
            {
                return;
            }

            try
            {
                var full = Path.GetFullPath(path);
                if (!Directory.Exists(full))
                {
                    return;
                }

                var watcher = new FileSystemWatcher(full)
                {
                    NotifyFilter = NotifyFilters.FileName |
                                   NotifyFilters.DirectoryName |
                                   NotifyFilters.LastWrite,
                    IncludeSubdirectories = true,
                    EnableRaisingEvents = false
                };

                watcher.Created += OnFolderEvent;
                watcher.Deleted += OnFolderEvent;
                watcher.Renamed += OnFolderEvent;
                watcher.Changed += OnFolderEvent;
                watcher.EnableRaisingEvents = true;

                _folderWatcher = watcher;
                WatchedFolder = full;
            }
            catch (Exception)
            {
                StopFolderLocked();
            }
        }
    }

    private void OnFileEvent(object sender, FileSystemEventArgs e) => ScheduleFile();

    private void OnFolderEvent(object sender, FileSystemEventArgs e) => ScheduleFolder();

    private void ScheduleFile()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _fileTimer ??= new Timer(OnFileTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _fileTimer.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private void ScheduleFolder()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _folderTimer ??= new Timer(OnFolderTimer, null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _folderTimer.Change(_debounce, Timeout.InfiniteTimeSpan);
        }
    }

    private void OnFileTimer(object? state)
    {
        string? path;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            path = WatchedFile;
        }

        if (path is not null)
        {
            FileChanged?.Invoke(path);
        }
    }

    private void OnFolderTimer(object? state)
    {
        string? path;
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            path = WatchedFolder;
        }

        if (path is not null)
        {
            FolderChanged?.Invoke(path);
        }
    }

    private void StopFileLocked()
    {
        if (_fileTimer is not null)
        {
            _fileTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        if (_fileWatcher is not null)
        {
            _fileWatcher.EnableRaisingEvents = false;
            _fileWatcher.Changed -= OnFileEvent;
            _fileWatcher.Created -= OnFileEvent;
            _fileWatcher.Deleted -= OnFileEvent;
            _fileWatcher.Renamed -= OnFileEvent;
            _fileWatcher.Dispose();
            _fileWatcher = null;
        }

        WatchedFile = null;
    }

    private void StopFolderLocked()
    {
        if (_folderTimer is not null)
        {
            _folderTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }

        if (_folderWatcher is not null)
        {
            _folderWatcher.EnableRaisingEvents = false;
            _folderWatcher.Created -= OnFolderEvent;
            _folderWatcher.Deleted -= OnFolderEvent;
            _folderWatcher.Renamed -= OnFolderEvent;
            _folderWatcher.Changed -= OnFolderEvent;
            _folderWatcher.Dispose();
            _folderWatcher = null;
        }

        WatchedFolder = null;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            StopFileLocked();
            StopFolderLocked();
            _fileTimer?.Dispose();
            _fileTimer = null;
            _folderTimer?.Dispose();
            _folderTimer = null;
        }
    }
}
