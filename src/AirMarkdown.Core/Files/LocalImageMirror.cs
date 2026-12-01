using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AirMarkdown.Core.Files;

/// <summary>
/// Resolves a GitHub raw image URL to a local file when the referenced repository is
/// checked out next to the document. This is an offline mirror, not a network request:
/// the preview only reads a local file that already exists. Without a local checkout the
/// image stays a placeholder.
/// </summary>
public static class LocalImageMirror
{
    /// <summary>Returns an existing local path, or null.</summary>
    public static string? TryResolve(string? url, string? documentDirectory)
    {
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(documentDirectory))
        {
            return null;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            return null;
        }

        var (repository, relativePath) = ParseGitHubPath(uri);
        if (repository is null || relativePath is null)
        {
            return null;
        }

        if (repository is "." or ".." ||
            repository.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            relativePath.Split('/').Any(segment => segment is "." or "..") ||
            relativePath.Length == 0)
        {
            return null;
        }

        var directory = new DirectoryInfo(Path.GetFullPath(documentDirectory));
        for (var depth = 0; depth < 4 && directory is not null; depth++)
        {
            foreach (var root in Roots(directory))
            {
                try
                {
                    var candidate = Path.GetFullPath(Path.Combine(
                        root,
                        repository,
                        relativePath.Replace('/', Path.DirectorySeparatorChar)));
                    var rootFull = Path.GetFullPath(root);
                    if (!candidate.StartsWith(
                            rootFull.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch
                {
                    // A malformed path is simply not a mirror.
                }
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static IEnumerable<string> Roots(DirectoryInfo directory)
    {
        yield return directory.FullName;
        if (directory.Parent is { } parent)
        {
            yield return parent.FullName;
        }
    }

    private static (string? Repository, string? RelativePath) ParseGitHubPath(Uri uri)
    {
        var host = uri.Host;
        var segments = uri.AbsolutePath
            .Trim('/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .Select(Uri.UnescapeDataString)
            .ToArray();

        if (host.Equals("raw.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
        {
            // /owner/repository/branch/path...
            if (segments.Length < 4)
            {
                return (null, null);
            }

            return (segments[1], string.Join('/', segments.Skip(3)));
        }

        if (host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("www.github.com", StringComparison.OrdinalIgnoreCase))
        {
            // /owner/repository/raw/branch/path...
            // /owner/repository/blob/branch/path...
            if (segments.Length < 5)
            {
                return (null, null);
            }

            var mode = segments[2];
            if (mode is not ("raw" or "blob"))
            {
                return (null, null);
            }

            return (segments[1], string.Join('/', segments.Skip(4)));
        }

        return (null, null);
    }
}
