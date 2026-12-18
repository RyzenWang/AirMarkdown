using System.Globalization;

namespace AirMarkdown.Core.Documents;

public enum TextDiffLineKind
{
    Same,
    Removed,
    Added,
    Omitted
}

/// <summary>One line of a current -> snapshot diff.</summary>
public sealed record TextDiffLine(TextDiffLineKind Kind, string Text);

/// <summary>
/// Bounded line-level diff used by the local history preview. It trims common prefix/suffix
/// first, uses an LCS matrix for reasonable change windows, and falls back to a delete/add
/// block for very large rewrites so a 1 MB history snapshot never allocates a huge table.
/// </summary>
public static class TextDiff
{
    public const int MaxOutputLines = 4000;
    private const long MaxLcsCells = 4_000_000;

    public static IReadOnlyList<TextDiffLine> Compare(string current, string snapshot)
    {
        var before = SplitLines(current);
        var after = SplitLines(snapshot);

        var prefix = 0;
        while (prefix < before.Length && prefix < after.Length &&
               string.Equals(before[prefix], after[prefix], StringComparison.Ordinal))
        {
            prefix++;
        }

        var suffix = 0;
        while (suffix < before.Length - prefix && suffix < after.Length - prefix &&
               string.Equals(before[before.Length - 1 - suffix], after[after.Length - 1 - suffix], StringComparison.Ordinal))
        {
            suffix++;
        }

        var rows = new List<TextDiffLine>();
        for (var i = 0; i < prefix; i++)
        {
            rows.Add(new TextDiffLine(TextDiffLineKind.Same, before[i]));
        }

        var oldCount = before.Length - prefix - suffix;
        var newCount = after.Length - prefix - suffix;
        if (oldCount > 0 && newCount > 0 && (long)oldCount * newCount <= MaxLcsCells)
        {
            AppendLcs(rows, before, after, prefix, oldCount, newCount);
        }
        else
        {
            for (var i = prefix; i < prefix + oldCount; i++)
            {
                rows.Add(new TextDiffLine(TextDiffLineKind.Removed, before[i]));
            }

            for (var i = prefix; i < prefix + newCount; i++)
            {
                rows.Add(new TextDiffLine(TextDiffLineKind.Added, after[i]));
            }
        }

        for (var i = before.Length - suffix; i < before.Length; i++)
        {
            rows.Add(new TextDiffLine(TextDiffLineKind.Same, before[i]));
        }

        if (rows.Count <= MaxOutputLines)
        {
            return rows;
        }

        var omitted = rows.Count - MaxOutputLines;
        var truncated = rows.GetRange(0, MaxOutputLines);
        truncated.Add(new TextDiffLine(
            TextDiffLineKind.Omitted,
            omitted.ToString(CultureInfo.InvariantCulture)));
        return truncated;
    }

    private static void AppendLcs(
        List<TextDiffLine> rows,
        string[] before,
        string[] after,
        int prefix,
        int oldCount,
        int newCount)
    {
        var table = new int[oldCount + 1, newCount + 1];
        for (var i = oldCount - 1; i >= 0; i--)
        {
            for (var j = newCount - 1; j >= 0; j--)
            {
                table[i, j] = string.Equals(
                    before[prefix + i],
                    after[prefix + j],
                    StringComparison.Ordinal)
                    ? table[i + 1, j + 1] + 1
                    : Math.Max(table[i + 1, j], table[i, j + 1]);
            }
        }

        var oldIndex = 0;
        var newIndex = 0;
        while (oldIndex < oldCount && newIndex < newCount)
        {
            if (string.Equals(before[prefix + oldIndex], after[prefix + newIndex], StringComparison.Ordinal))
            {
                rows.Add(new TextDiffLine(TextDiffLineKind.Same, before[prefix + oldIndex]));
                oldIndex++;
                newIndex++;
            }
            else if (table[oldIndex + 1, newIndex] >= table[oldIndex, newIndex + 1])
            {
                rows.Add(new TextDiffLine(TextDiffLineKind.Removed, before[prefix + oldIndex]));
                oldIndex++;
            }
            else
            {
                rows.Add(new TextDiffLine(TextDiffLineKind.Added, after[prefix + newIndex]));
                newIndex++;
            }
        }

        while (oldIndex < oldCount)
        {
            rows.Add(new TextDiffLine(TextDiffLineKind.Removed, before[prefix + oldIndex++]));
        }

        while (newIndex < newCount)
        {
            rows.Add(new TextDiffLine(TextDiffLineKind.Added, after[prefix + newIndex++]));
        }
    }

    private static string[] SplitLines(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        if (normalized.EndsWith('\n'))
        {
            normalized = normalized[..^1];
        }

        return normalized.Length == 0 ? [] : normalized.Split('\n');
    }
}
