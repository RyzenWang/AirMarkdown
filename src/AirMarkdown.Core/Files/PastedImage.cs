using System.Globalization;

namespace AirMarkdown.Core.Files;

/// <summary>
/// Where a pasted image lands and how the Markdown link to it reads. The window only calls
/// these rules, so the naming and path escaping stay unit-testable.
/// </summary>
public static class PastedImage
{
    /// <summary>Subfolder created next to the document for pasted images.</summary>
    public const string AssetsFolderName = "assets";

    /// <summary>
    /// Returns the folder that should receive a paste, or null when the document has no
    /// location yet (an untitled buffer with no folder open).
    /// </summary>
    public static string? AssetsFolderFor(string? documentPath, string? folder)
    {
        string? basis = null;
        if (!string.IsNullOrWhiteSpace(documentPath))
        {
            basis = Path.GetDirectoryName(Path.GetFullPath(documentPath));
        }

        if (string.IsNullOrEmpty(basis) && !string.IsNullOrWhiteSpace(folder))
        {
            basis = Path.GetFullPath(folder);
        }

        return string.IsNullOrEmpty(basis) ? null : Path.Combine(basis, AssetsFolderName);
    }

    /// <summary>
    /// Names a paste by local time so a burst of pastes stays ordered and readable.
    /// <paramref name="sequence"/> is used only to break a same-second collision.
    /// </summary>
    public static string BuildFileName(DateTime localTime, int sequence = 0)
    {
        var stamp = localTime.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        return sequence <= 0
            ? $"pasted-{stamp}.png"
            : $"pasted-{stamp}-{sequence}.png";
    }

    /// <summary>
    /// Builds the Markdown link destination: relative to the document folder, forward slashes
    /// on every platform, wrapped in angle brackets when the path contains characters that
    /// would otherwise end the destination early.
    /// </summary>
    public static string ToMarkdownDestination(string documentDirectory, string imagePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(documentDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(imagePath);

        var relative = Path
            .GetRelativePath(Path.GetFullPath(documentDirectory), Path.GetFullPath(imagePath))
            .Replace('\\', '/');

        return NeedsBrackets(relative) ? $"<{relative}>" : relative;
    }

    private static bool NeedsBrackets(string destination)
    {
        foreach (var character in destination)
        {
            if (character is ' ' or '(' or ')' or '<' or '>')
            {
                return true;
            }
        }

        return false;
    }
}
