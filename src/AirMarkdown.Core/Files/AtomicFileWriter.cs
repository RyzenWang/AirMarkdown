using System.Text;

namespace AirMarkdown.Core.Files;

/// <summary>
/// Writes a file by writing a temporary sibling and replacing the destination. A failed
/// replace falls back to an in-place write and keeps a .bak copy of the previous bytes.
/// </summary>
public static class AtomicFileWriter
{
    public static void WriteAllBytes(
        string path,
        ReadOnlySpan<byte> bytes,
        bool keepBackupOnFallback = true,
        bool flushToDisk = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The folder does not exist: {directory}");
        }

        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        var existed = File.Exists(path);
        try
        {
            using (var stream = new FileStream(
                       temporary,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       bufferSize: 64 * 1024,
                       FileOptions.SequentialScan))
            {
                stream.Write(bytes);
                if (flushToDisk)
                {
                    stream.Flush(flushToDisk: true);
                }
            }

            if (!existed)
            {
                File.Move(temporary, path);
                return;
            }

            try
            {
                if (OperatingSystem.IsWindows())
                {
                    File.Replace(temporary, path, destinationBackupFileName: null);
                }
                else
                {
                    File.Move(temporary, path, overwrite: true);
                }
            }
            catch (IOException)
            {
                WriteInPlace(path, bytes, keepBackupOnFallback, flushToDisk);
            }
            catch (UnauthorizedAccessException)
            {
                WriteInPlace(path, bytes, keepBackupOnFallback, flushToDisk);
            }
        }
        finally
        {
            TryDelete(temporary);
        }
    }

    public static async Task WriteAllBytesAsync(
        string path,
        ReadOnlyMemory<byte> bytes,
        bool keepBackupOnFallback = true,
        CancellationToken cancellationToken = default,
        bool flushToDisk = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            throw new DirectoryNotFoundException($"The folder does not exist: {directory}");
        }

        var temporary = Path.Combine(directory, "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        var existed = File.Exists(path);
        try
        {
            await using (var stream = new FileStream(
                             temporary,
                             FileMode.CreateNew,
                             FileAccess.Write,
                             FileShare.None,
                             bufferSize: 64 * 1024,
                             FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await stream.WriteAsync(bytes, cancellationToken).ConfigureAwait(false);
                await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
                if (flushToDisk)
                {
                    stream.Flush(flushToDisk: true);
                }
            }

            if (!existed)
            {
                File.Move(temporary, path);
                return;
            }

            try
            {
                if (OperatingSystem.IsWindows())
                {
                    File.Replace(temporary, path, destinationBackupFileName: null);
                }
                else
                {
                    File.Move(temporary, path, overwrite: true);
                }
            }
            catch (IOException)
            {
                WriteInPlace(path, bytes.Span, keepBackupOnFallback, flushToDisk);
            }
            catch (UnauthorizedAccessException)
            {
                WriteInPlace(path, bytes.Span, keepBackupOnFallback, flushToDisk);
            }
        }
        finally
        {
            TryDelete(temporary);
        }
    }

    public static void WriteAllText(string path, string text, Encoding encoding, bool keepBackupOnFallback = true) =>
        WriteAllBytes(path, encoding.GetBytes(text), keepBackupOnFallback);

    private static void WriteInPlace(string path, ReadOnlySpan<byte> bytes, bool keepBackup, bool flushToDisk)
    {
        if (keepBackup && File.Exists(path))
        {
            try
            {
                File.Copy(path, path + ".bak", overwrite: true);
            }
            catch
            {
                // A missing backup only weakens recovery; the write still has to happen.
            }
        }

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        stream.Write(bytes);
        if (flushToDisk)
        {
            stream.Flush(flushToDisk: true);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
            // Best effort: a leftover temp file must not turn a successful save into an error.
        }
    }
}
