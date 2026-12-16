using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using AirMarkdown.Core.Settings;

namespace AirMarkdown.Core.Files;

/// <summary>A crash-recovery draft. The text lives here, not next to the original file.</summary>
public sealed record DraftRecord
{
    public string Id { get; init; } = string.Empty;

    /// <summary>Null for an untitled document.</summary>
    public string? OriginalPath { get; init; }

    public DateTimeOffset SavedAtUtc { get; init; }

    public TextEncodingKind Encoding { get; init; } = TextEncodingKind.Utf8;

    public string Newline { get; init; } = NewlineText.Lf;

    public string Text { get; init; } = string.Empty;

    public string DisplayName =>
        string.IsNullOrEmpty(OriginalPath) ? "untitled.md" : Path.GetFileName(OriginalPath);
}

/// <summary>
/// Writes unsaved text every few seconds so a crash does not lose it. Drafts are
/// independent files in the drafts directory; opening one never touches the original.
/// </summary>
public sealed class DraftStore
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public DraftStore(string? draftsDirectory = null)
    {
        DraftsDirectory = draftsDirectory ?? AppPaths.DraftsDirectory;
    }

    public string DraftsDirectory { get; }

    public static string IdFor(string? originalPath)
    {
        if (string.IsNullOrWhiteSpace(originalPath))
        {
            return "untitled";
        }

        var normalized = Path.GetFullPath(originalPath);
        if (OperatingSystem.IsWindows())
        {
            normalized = normalized.ToLowerInvariant();
        }
        else
        {
            // Paths are case-sensitive on Linux, so folding them would collide two drafts.
            normalized = normalized.Replace('\\', '/');
        }

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(hash.AsSpan(0, 12)).ToLowerInvariant();
    }

    public string PathFor(string id) => Path.Combine(DraftsDirectory, id + ".json");

    public async Task<DraftRecord> SaveAsync(
        string? originalPath,
        string text,
        TextEncodingKind encoding,
        string newline,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(DraftsDirectory);
        var id = IdFor(originalPath);
        var record = new DraftRecord
        {
            Id = id,
            OriginalPath = string.IsNullOrWhiteSpace(originalPath) ? null : Path.GetFullPath(originalPath),
            SavedAtUtc = DateTimeOffset.UtcNow,
            Encoding = encoding,
            Newline = newline,
            Text = text
        };

        var bytes = await Task.Run(
                () => Utf8NoBom.GetBytes(JsonSerializer.Serialize(record, SettingsJsonContext.Default.DraftRecord)),
                cancellationToken)
            .ConfigureAwait(false);
        await AtomicFileWriter.WriteAllBytesAsync(
                PathFor(id),
                bytes,
                cancellationToken: cancellationToken,
                flushToDisk: false)
            .ConfigureAwait(false);
        return record;
    }

    public DraftRecord? Load(string id)
    {
        try
        {
            var path = PathFor(id);
            if (!File.Exists(path))
            {
                return null;
            }

            return JsonSerializer.Deserialize(File.ReadAllText(path, Encoding.UTF8), SettingsJsonContext.Default.DraftRecord);
        }
        catch
        {
            return null;
        }
    }

    public IReadOnlyList<DraftRecord> List()
    {
        try
        {
            if (!Directory.Exists(DraftsDirectory))
            {
                return [];
            }

            var records = new List<DraftRecord>();
            foreach (var file in Directory.EnumerateFiles(DraftsDirectory, "*.json"))
            {
                try
                {
                    var record = JsonSerializer.Deserialize(
                        File.ReadAllText(file, Encoding.UTF8),
                        SettingsJsonContext.Default.DraftRecord);
                    if (record is not null && !string.IsNullOrEmpty(record.Text))
                    {
                        records.Add(record);
                    }
                }
                catch
                {
                    // A half-written draft is ignored; the next save replaces it.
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

    public void Delete(DraftRecord draft) => DeleteById(draft.Id);

    public void DeleteById(string id)
    {
        try
        {
            var path = PathFor(id);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // A draft that cannot be removed is harmless; it will be shown next start.
        }
    }

    public void DeleteForPath(string? originalPath) => DeleteById(IdFor(originalPath));
}
