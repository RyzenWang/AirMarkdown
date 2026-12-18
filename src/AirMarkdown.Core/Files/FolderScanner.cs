namespace AirMarkdown.Core.Files;

public sealed record FolderEntry(
    string Name,
    string FullPath,
    bool IsDirectory,
    int Depth = 0,
    bool IsExpanded = false);

/// <summary>
/// Natural ordering for file names: ch2 comes before ch10, and 02 before 2 only as a
/// tie-break. Directories are listed before files by the scanner.
/// </summary>
public sealed class NaturalNameComparer : IComparer<string>
{
    public static NaturalNameComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        var xi = 0;
        var yi = 0;
        while (xi < x.Length && yi < y.Length)
        {
            var xDigit = char.IsAsciiDigit(x[xi]);
            var yDigit = char.IsAsciiDigit(y[yi]);
            if (xDigit && yDigit)
            {
                var xEnd = xi;
                while (xEnd < x.Length && char.IsAsciiDigit(x[xEnd]))
                {
                    xEnd++;
                }

                var yEnd = yi;
                while (yEnd < y.Length && char.IsAsciiDigit(y[yEnd]))
                {
                    yEnd++;
                }

                var xNumber = x.AsSpan(xi, xEnd - xi);
                var yNumber = y.AsSpan(yi, yEnd - yi);
                while (xNumber.Length > 0 && xNumber[0] == '0')
                {
                    xNumber = xNumber[1..];
                }

                while (yNumber.Length > 0 && yNumber[0] == '0')
                {
                    yNumber = yNumber[1..];
                }
                var numberCompare = xNumber.Length != yNumber.Length
                    ? xNumber.Length.CompareTo(yNumber.Length)
                    : xNumber.SequenceCompareTo(yNumber);
                if (numberCompare != 0)
                {
                    return numberCompare;
                }

                xi = xEnd;
                yi = yEnd;
                continue;
            }

            var xChar = char.ToUpperInvariant(x[xi]);
            var yChar = char.ToUpperInvariant(y[yi]);
            if (xChar != yChar)
            {
                return xChar.CompareTo(yChar);
            }

            xi++;
            yi++;
        }

        var lengthCompare = (x.Length - xi).CompareTo(y.Length - yi);
        return lengthCompare != 0 ? lengthCompare : string.CompareOrdinal(x, y);
    }
}

public static class FolderScanner
{
    private static readonly HashSet<string> MarkdownExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".md",
        ".markdown",
        ".mdown",
        ".mkd"
    };

    public static bool IsMarkdownFile(string path) =>
        MarkdownExtensions.Contains(Path.GetExtension(path));

    public static IReadOnlyList<FolderEntry> Scan(string folder, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var directory = new DirectoryInfo(folder);
        if (!directory.Exists)
        {
            throw new DirectoryNotFoundException($"The folder does not exist: {folder}");
        }

        var directories = new List<FolderEntry>();
        var files = new List<FolderEntry>();
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                if ((entry.Attributes & FileAttributes.Hidden) != 0 || entry.Name.StartsWith('.'))
                {
                    continue;
                }

                if (entry is DirectoryInfo)
                {
                    directories.Add(new FolderEntry(entry.Name, entry.FullName, IsDirectory: true));
                }
                else if (MarkdownExtensions.Contains(entry.Extension))
                {
                    files.Add(new FolderEntry(entry.Name, entry.FullName, IsDirectory: false));
                }
            }
            catch
            {
                // A disappearing entry or a permission error skips one row, not the scan.
            }
        }

        directories.Sort(static (left, right) => NaturalNameComparer.Instance.Compare(left.Name, right.Name));
        files.Sort(static (left, right) => NaturalNameComparer.Instance.Compare(left.Name, right.Name));
        directories.AddRange(files);
        return directories;
    }

    public static async Task<IReadOnlyList<FolderEntry>> ScanAsync(
        string folder,
        CancellationToken cancellationToken = default) =>
        await Task.Run(() => Scan(folder, cancellationToken), cancellationToken).ConfigureAwait(false);

    /// <summary>
    /// Flattens a folder tree to the rows currently visible. Only directories present in
    /// <paramref name="expandedFolders"/> recurse; each child gets its parent's depth + 1.
    /// </summary>
    public static IReadOnlyList<FolderEntry> ScanVisible(
        string folder,
        IReadOnlySet<string> expandedFolders,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentNullException.ThrowIfNull(expandedFolders);
        var rows = new List<FolderEntry>();
        AppendLevel(folder, depth: 0);
        return rows;

        void AppendLevel(string directory, int depth)
        {
            IReadOnlyList<FolderEntry> entries;
            try
            {
                entries = Scan(directory, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // A folder that vanished or cannot be listed simply contributes no rows.
                return;
            }

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var expanded = entry.IsDirectory && expandedFolders.Contains(entry.FullPath);
                rows.Add(entry with { Depth = depth, IsExpanded = expanded });
                if (expanded)
                {
                    AppendLevel(entry.FullPath, depth + 1);
                }
            }
        }
    }

    public static async Task<IReadOnlyList<FolderEntry>> ScanVisibleAsync(
        string folder,
        IReadOnlySet<string> expandedFolders,
        CancellationToken cancellationToken = default) =>
        await Task.Run(() => ScanVisible(folder, expandedFolders, cancellationToken), cancellationToken)
            .ConfigureAwait(false);

    /// <summary>Flattens the whole subtree (used while a file filter is active).</summary>
    public static IReadOnlyList<FolderEntry> ScanAll(
        string folder,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        var rows = new List<FolderEntry>();
        Append(folder, depth: 0);
        return rows;

        void Append(string directory, int depth)
        {
            IReadOnlyList<FolderEntry> entries;
            try
            {
                entries = Scan(directory, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                return;
            }

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rows.Add(entry with { Depth = depth, IsExpanded = entry.IsDirectory });
                if (entry.IsDirectory)
                {
                    Append(entry.FullPath, depth + 1);
                }
            }
        }
    }

    public static async Task<IReadOnlyList<FolderEntry>> ScanAllAsync(
        string folder,
        CancellationToken cancellationToken = default) =>
        await Task.Run(() => ScanAll(folder, cancellationToken), cancellationToken).ConfigureAwait(false);
}
