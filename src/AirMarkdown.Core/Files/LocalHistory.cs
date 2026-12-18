using System.Text;
using System.Text.Json;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.Core.Files;

/// <summary>One saved revision. Kept locally, never uploaded.</summary>
public sealed record HistoryRecord
{
    public string Id { get; init; } = string.Empty;

    public string OriginalPath { get; init; } = string.Empty;

    public DateTimeOffset SavedAtUtc { get; init; }

    public TextEncodingKind Encoding { get; init; } = TextEncodingKind.Utf8;

    public string Newline { get; init; } = NewlineText.Lf;

    public string Text { get; init; } = string.Empty;

    /// <summary>"save", "before-save" or "external-overwrite".</summary>
    public string Source { get; init; } = "save";

    public int Characters => Text.Length;
}

/// <summary>
/// Bounded local snapshots of saved revisions. This is the "I saved over something"
/// safety net: snapshots live under the local app-data folder, not next to the document.
/// </summary>
public sealed class LocalHistory
{
    public const int SnapshotsPerFile = 20;
    public const int MaxTextCharacters = 1_000_000;

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public LocalHistory(string? historyDirectory = null)
    {
        HistoryDirectory = historyDirectory ?? AppPaths.HistoryDirectory;
    }

    public string HistoryDirectory { get; }

    public string DirectoryFor(string path) =>
        Path.Combine(HistoryDirectory, DraftStore.IdFor(Path.GetFullPath(path)));

    public async Task<HistoryRecord?> RecordAsync(
        string path,
        string text,
        TextEncodingKind encoding,
        string newline,
        string source = "save",
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path) ||
            text.Length == 0 ||
            text.Length > MaxTextCharacters)
        {
            return null;
        }

        var directory = DirectoryFor(path);
        Directory.CreateDirectory(directory);

        var record = new HistoryRecord
        {
            Id = DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" +
                 Random.Shared.Next(1000, 10000).ToString(),
            OriginalPath = Path.GetFullPath(path),
            SavedAtUtc = DateTimeOffset.UtcNow,
            Encoding = encoding,
            Newline = newline,
            Text = text,
            Source = source
        };

        var bytes = await Task.Run(
                () => Utf8NoBom.GetBytes(
                    JsonSerializer.Serialize(record, SettingsJsonContext.Default.HistoryRecord)),
                cancellationToken)
            .ConfigureAwait(false);
        await AtomicFileWriter.WriteAllBytesAsync(
                Path.Combine(directory, record.Id + ".json"),
                bytes,
                cancellationToken: cancellationToken,
                flushToDisk: false)
            .ConfigureAwait(false);
        Prune(directory);
        return record;
    }

    /// <summary>
    /// Records a safety-net revision unless the newest snapshot already has exactly this text.
    /// Used for the current disk version before an overwrite, avoiding duplicate saves.
    /// </summary>
    public async Task<HistoryRecord?> RecordIfChangedAsync(
        string path,
        string text,
        TextEncodingKind encoding,
        string newline,
        string source = "save",
        CancellationToken cancellationToken = default)
    {
        var latest = List(path).FirstOrDefault();
        if (latest is not null && string.Equals(latest.Text, text, StringComparison.Ordinal))
        {
            return null;
        }

        return await RecordAsync(path, text, encoding, newline, source, cancellationToken)
            .ConfigureAwait(false);
    }

    public IReadOnlyList<HistoryRecord> List(string path)
    {
        try
        {
            var directory = DirectoryFor(path);
            if (!Directory.Exists(directory))
            {
                return [];
            }

            var records = new List<HistoryRecord>();
            foreach (var file in Directory.EnumerateFiles(directory, "*.json"))
            {
                try
                {
                    var record = JsonSerializer.Deserialize(
                        File.ReadAllText(file, Encoding.UTF8),
                        SettingsJsonContext.Default.HistoryRecord);
                    if (record is not null && !string.IsNullOrEmpty(record.Text))
                    {
                        records.Add(record);
                    }
                }
                catch
                {
                    // A half-written snapshot is ignored; future saves remain usable.
                }
            }

            records.Sort(static (left, right) => right.SavedAtUtc.CompareTo(left.SavedAtUtc));
            return records;
        }
        catch
        {
            return [];
        }
    }

    public HistoryRecord? Load(string path, string id)
    {
        try
        {
            var file = Path.Combine(DirectoryFor(path), id + ".json");
            if (!File.Exists(file))
            {
                return null;
            }

            return JsonSerializer.Deserialize(
                File.ReadAllText(file, Encoding.UTF8),
                SettingsJsonContext.Default.HistoryRecord);
        }
        catch
        {
            return null;
        }
    }

    public void DeleteAll(string path)
    {
        try
        {
            var directory = DirectoryFor(path);
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, recursive: true);
            }
        }
        catch
        {
            // A snapshot that cannot be removed is harmless.
        }
    }

    private static void Prune(string directory)
    {
        try
        {
            var files = new DirectoryInfo(directory)
                .EnumerateFiles("*.json")
                .OrderByDescending(file => file.Name, StringComparer.Ordinal)
                .Skip(SnapshotsPerFile)
                .ToArray();
            foreach (var file in files)
            {
                try
                {
                    file.Delete();
                }
                catch
                {
                    // Best effort.
                }
            }
        }
        catch
        {
            // Best effort.
        }
    }
}
