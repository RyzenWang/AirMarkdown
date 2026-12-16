using AirMarkdown.Core.Documents;

namespace AirMarkdown.Core.Files;

public sealed record FolderSearchHit(
    string Path,
    int LineNumber,
    int Column,
    int Offset,
    int Length,
    string LineText);

/// <summary>Read-only search across the Markdown files under the open folder.</summary>
public static class FolderSearch
{
    public const int MaxResults = 200;
    private const long MaxFileBytes = 2_000_000;

    public static async Task<IReadOnlyList<FolderSearchHit>> SearchAsync(
        string folder,
        string query,
        TextSearchOptions options,
        int maxResults = MaxResults,
        CancellationToken cancellationToken = default) =>
        await Task.Run(
            () => Search(folder, query, options, maxResults, cancellationToken),
            cancellationToken).ConfigureAwait(false);

    public static IReadOnlyList<FolderSearchHit> Search(
        string folder,
        string query,
        TextSearchOptions options,
        int maxResults = MaxResults,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folder) ||
            string.IsNullOrEmpty(query) ||
            !Directory.Exists(folder))
        {
            return [];
        }

        var results = new List<FolderSearchHit>();
        foreach (var file in EnumerateMarkdownFiles(folder, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var info = new FileInfo(file);
                if (!info.Exists || info.Length == 0 || info.Length > MaxFileBytes)
                {
                    continue;
                }

                var text = File.ReadAllText(file);
                AddHits(file, text, query, options, results, maxResults);
                if (results.Count >= maxResults)
                {
                    break;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // A single unreadable file does not abort the folder search.
            }
        }

        results.Sort(static (left, right) =>
        {
            var path = StringComparer.OrdinalIgnoreCase.Compare(left.Path, right.Path);
            return path != 0 ? path : left.Offset.CompareTo(right.Offset);
        });
        return results.Count <= maxResults ? results : results.GetRange(0, maxResults);
    }

    /// <summary>Lists the Markdown files under a folder for quick-open.</summary>
    public static IReadOnlyList<string> ListMarkdownFiles(
        string folder,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return [];
        }

        var files = EnumerateMarkdownFiles(folder, cancellationToken).Take(2000).ToList();
        files.Sort(static (left, right) =>
        {
            var name = NaturalNameComparer.Instance.Compare(Path.GetFileName(left), Path.GetFileName(right));
            return name != 0 ? name : StringComparer.OrdinalIgnoreCase.Compare(left, right);
        });
        return files;
    }

    private static void AddHits(
        string path,
        string text,
        string query,
        TextSearchOptions options,
        List<FolderSearchHit> results,
        int maxResults)
    {
        var lineNumber = 1;
        var lineStart = 0;
        while (lineStart <= text.Length && results.Count < maxResults)
        {
            var lineEnd = text.IndexOf('\n', lineStart);
            var next = lineEnd < 0 ? text.Length : lineEnd + 1;
            var rawLine = text.AsSpan(lineStart, (lineEnd < 0 ? text.Length : lineEnd) - lineStart);
            if (rawLine.Length > 0 && rawLine[^1] == '\r')
            {
                rawLine = rawLine[..^1];
            }

            var line = rawLine.ToString();
            var cursor = 0;
            while (cursor < line.Length && results.Count < maxResults)
            {
                if (!TextSearch.TryFindNext(line, query, cursor, options, backwards: false, out var match))
                {
                    break;
                }

                results.Add(new FolderSearchHit(
                    path,
                    lineNumber,
                    match.Index + 1,
                    lineStart + match.Index,
                    match.Length,
                    line.Trim()));
                cursor = match.Index + Math.Max(1, match.Length);
            }

            if (lineEnd < 0)
            {
                break;
            }

            lineStart = next;
            lineNumber++;
            if (lineStart == text.Length)
            {
                break;
            }
        }
    }

    private static IEnumerable<string> EnumerateMarkdownFiles(
        string folder,
        CancellationToken cancellationToken)
    {
        var pending = new Stack<string>();
        pending.Push(folder);
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = pending.Pop();
            IEnumerable<string> files;
            IEnumerable<string> directories;
            try
            {
                files = Directory.EnumerateFiles(directory);
                directories = Directory.EnumerateDirectories(directory);
            }
            catch
            {
                continue;
            }

            foreach (var file in files)
            {
                if (FolderScanner.IsMarkdownFile(file) &&
                    !Path.GetFileName(file).StartsWith('.'))
                {
                    yield return file;
                }
            }

            foreach (var child in directories)
            {
                var name = Path.GetFileName(child);
                if (name.Length == 0 || name.StartsWith('.') || name.StartsWith('_'))
                {
                    continue;
                }

                try
                {
                    if ((File.GetAttributes(child) & FileAttributes.Hidden) == 0)
                    {
                        pending.Push(child);
                    }
                }
                catch
                {
                    // Ignore folders that disappear or cannot be inspected.
                }
            }
        }
    }
}
