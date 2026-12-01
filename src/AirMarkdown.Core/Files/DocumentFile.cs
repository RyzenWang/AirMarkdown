using System.Text;

namespace AirMarkdown.Core.Files;

public sealed record LoadedDocument(
    string Path,
    string Text,
    TextEncodingKind Encoding,
    string Newline,
    long Length,
    DateTime LastWriteTimeUtc,
    bool IsReadOnly,
    bool IsTooLarge)
{
    public bool HasChangedOnDisk()
    {
        try
        {
            var info = new FileInfo(Path);
            if (!info.Exists)
            {
                return true;
            }

            return info.Length != Length ||
                   info.LastWriteTimeUtc != LastWriteTimeUtc;
        }
        catch
        {
            return true;
        }
    }
}

public sealed record SaveResult(
    bool Success,
    long BytesWritten,
    bool CreatedFile,
    bool UsedBackupFallback,
    DateTime LastWriteTimeUtc,
    string? Error)
{
    public static SaveResult Failed(string error) => new(false, 0, false, false, default, error);
}

/// <summary>
/// Reads and writes Markdown files while preserving encoding and newline style. Reading
/// never blocks a UI thread by itself; callers choose the thread.
/// </summary>
public static class DocumentFile
{
    public const long EditableByteLimit = 10L * 1024 * 1024;

    public static LoadedDocument Load(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = System.IO.Path.GetFullPath(path);
        var info = new FileInfo(fullPath);
        if (!info.Exists)
        {
            throw new FileNotFoundException("The file does not exist.", fullPath);
        }

        var bytes = File.ReadAllBytes(fullPath);
        cancellationToken.ThrowIfCancellationRequested();

        var (encoding, bomLength) = DetectEncoding(bytes);
        var text = Decode(bytes, bomLength, encoding);
        var newline = NewlineText.Detect(text);
        var readOnly = (info.Attributes & FileAttributes.ReadOnly) != 0;
        var tooLarge = bytes.LongLength > EditableByteLimit;

        return new LoadedDocument(
            fullPath,
            text,
            encoding,
            newline,
            info.Length,
            info.LastWriteTimeUtc,
            readOnly,
            tooLarge);
    }

    public static async Task<LoadedDocument> LoadAsync(string path, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = System.IO.Path.GetFullPath(path);
        var info = new FileInfo(fullPath);
        if (!info.Exists)
        {
            throw new FileNotFoundException("The file does not exist.", fullPath);
        }

        var bytes = await File.ReadAllBytesAsync(fullPath, cancellationToken).ConfigureAwait(false);

        var (encoding, bomLength) = DetectEncoding(bytes);
        var text = Decode(bytes, bomLength, encoding);
        var newline = NewlineText.Detect(text);
        var readOnly = (info.Attributes & FileAttributes.ReadOnly) != 0;
        var tooLarge = bytes.LongLength > EditableByteLimit;

        return new LoadedDocument(
            fullPath,
            text,
            encoding,
            newline,
            info.Length,
            info.LastWriteTimeUtc,
            readOnly,
            tooLarge);
    }

    public static SaveResult Save(
        string path,
        string text,
        TextEncodingKind encoding,
        string newline,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var fullPath = System.IO.Path.GetFullPath(path);
            var existed = File.Exists(fullPath);
            var bytes = Encode(NewlineText.Apply(text, newline), encoding);
            AtomicFileWriter.WriteAllBytes(fullPath, bytes);
            var info = new FileInfo(fullPath);
            return new SaveResult(
                true,
                bytes.LongLength,
                !existed,
                false,
                info.Exists ? info.LastWriteTimeUtc : DateTime.UtcNow,
                null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return SaveResult.Failed(exception.Message);
        }
    }

    public static async Task<SaveResult> SaveAsync(
        string path,
        string text,
        TextEncodingKind encoding,
        string newline,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            var fullPath = System.IO.Path.GetFullPath(path);
            var existed = File.Exists(fullPath);
            var bytes = await Task.Run(
                    () => Encode(NewlineText.Apply(text, newline), encoding),
                    cancellationToken)
                .ConfigureAwait(false);
            await AtomicFileWriter.WriteAllBytesAsync(fullPath, bytes, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            var info = new FileInfo(fullPath);
            return new SaveResult(
                true,
                bytes.LongLength,
                !existed,
                false,
                info.Exists ? info.LastWriteTimeUtc : DateTime.UtcNow,
                null);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return SaveResult.Failed(exception.Message);
        }
    }

    public static (TextEncodingKind Encoding, int BomLength) DetectEncoding(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 &&
            bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return (TextEncodingKind.Utf8Bom, 3);
        }

        if (bytes.Length >= 2)
        {
            if (bytes[0] == 0xFF && bytes[1] == 0xFE)
            {
                // FF FE 00 00 is UTF-32 LE, which is not in the supported set.
                if (!(bytes.Length >= 4 && bytes[2] == 0x00 && bytes[3] == 0x00))
                {
                    return (TextEncodingKind.Utf16Le, 2);
                }
            }

            if (bytes[0] == 0xFE && bytes[1] == 0xFF)
            {
                return (TextEncodingKind.Utf16Be, 2);
            }
        }

        // UTF-16 without a BOM has a strong null-byte signature in ASCII-heavy files.
        if (bytes.Length >= 4 && LooksLikeUtf16(bytes, out var littleEndian))
        {
            return (littleEndian ? TextEncodingKind.Utf16Le : TextEncodingKind.Utf16Be, 0);
        }

        return (TextEncodingKind.Utf8, 0);
    }

    private static bool LooksLikeUtf16(ReadOnlySpan<byte> bytes, out bool littleEndian)
    {
        var sample = Math.Min(bytes.Length, 4096);
        var evenZero = 0;
        var oddZero = 0;
        for (var i = 0; i + 1 < sample; i += 2)
        {
            if (bytes[i] == 0)
            {
                evenZero++;
            }

            if (bytes[i + 1] == 0)
            {
                oddZero++;
            }
        }

        var pairs = sample / 2;
        littleEndian = oddZero > pairs / 2 && evenZero < pairs / 8;
        if (littleEndian)
        {
            return true;
        }

        if (evenZero > pairs / 2 && oddZero < pairs / 8)
        {
            littleEndian = false;
            return true;
        }

        return false;
    }

    private static string Decode(byte[] bytes, int offset, TextEncodingKind encoding)
    {
        if (offset >= bytes.Length)
        {
            return string.Empty;
        }

        var payload = bytes.AsSpan(offset);
        return encoding switch
        {
            TextEncodingKind.Utf16Le => new UnicodeEncoding(bigEndian: false, byteOrderMark: false)
                .GetString(payload),
            TextEncodingKind.Utf16Be => new UnicodeEncoding(bigEndian: true, byteOrderMark: false)
                .GetString(payload),
            _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false)
                .GetString(payload)
        };
    }

    private static byte[] Encode(string text, TextEncodingKind encoding)
    {
        Encoding bodyEncoding = encoding switch
        {
            TextEncodingKind.Utf16Le => new UnicodeEncoding(bigEndian: false, byteOrderMark: false),
            TextEncodingKind.Utf16Be => new UnicodeEncoding(bigEndian: true, byteOrderMark: false),
            _ => new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        };
        var body = bodyEncoding.GetBytes(text);

        return encoding switch
        {
            TextEncodingKind.Utf8Bom => [0xEF, 0xBB, 0xBF, .. body],
            TextEncodingKind.Utf16Le => [0xFF, 0xFE, .. body],
            TextEncodingKind.Utf16Be => [0xFE, 0xFF, .. body],
            _ => body
        };
    }
}
