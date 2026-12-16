using System.Text.RegularExpressions;

namespace AirMarkdown.Core.Documents;

/// <summary>Options shared by the editor find bar and the folder-wide search.</summary>
public sealed record TextSearchOptions(
    bool MatchCase = false,
    bool WholeWord = false,
    bool Regex = false);

public readonly record struct TextMatch(int Index, int Length);

/// <summary>Small, allocation-light text matcher used by both search surfaces.</summary>
public static class TextSearch
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromMilliseconds(250);

    public static bool TryFindNext(
        string text,
        string query,
        int start,
        TextSearchOptions options,
        bool backwards,
        out TextMatch match)
    {
        match = default;
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return false;
        }

        start = Math.Clamp(start, 0, text.Length);
        if (options.Regex)
        {
            return TryFindRegex(text, query, start, options, backwards, out match);
        }

        if (backwards)
        {
            var searchStart = Math.Min(start + query.Length, text.Length);
            if (searchStart < 0)
            {
                return false;
            }

            var index = text.LastIndexOf(
                query,
                searchStart - 1,
                searchStart,
                options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            while (index >= 0)
            {
                if (!options.WholeWord || IsWholeWord(text, index, query.Length))
                {
                    match = new TextMatch(index, query.Length);
                    return true;
                }

                if (index == 0)
                {
                    break;
                }

                index = text.LastIndexOf(
                    query,
                    index - 1,
                    index,
                    options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            }

            return false;
        }

        var cursor = start;
        while (cursor <= text.Length - query.Length)
        {
            var index = text.IndexOf(
                query,
                cursor,
                options.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
            if (index < 0)
            {
                return false;
            }

            if (!options.WholeWord || IsWholeWord(text, index, query.Length))
            {
                match = new TextMatch(index, query.Length);
                return true;
            }

            cursor = index + 1;
        }

        return false;
    }

    public static int CountMatches(string text, string query, TextSearchOptions options, int limit = 5000)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return 0;
        }

        var count = 0;
        if (options.Regex)
        {
            try
            {
                var regex = BuildRegex(query, options);
                count = regex.Matches(text).Count;
            }
            catch (ArgumentException)
            {
                return 0;
            }

            return Math.Min(count, limit);
        }

        var start = 0;
        while (start <= text.Length - query.Length && count < limit)
        {
            if (!TryFindNext(text, query, start, options, backwards: false, out var match))
            {
                break;
            }

            count++;
            start = match.Index + Math.Max(1, match.Length);
        }

        return count;
    }

    public static string ReplaceAll(
        string text,
        string query,
        string replacement,
        TextSearchOptions options)
    {
        if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(query))
        {
            return text;
        }

        if (options.Regex)
        {
            try
            {
                return BuildRegex(query, options).Replace(text, replacement);
            }
            catch (ArgumentException)
            {
                return text;
            }
        }

        var builder = new System.Text.StringBuilder(text.Length);
        var cursor = 0;
        while (cursor <= text.Length)
        {
            if (!TryFindNext(text, query, cursor, options, backwards: false, out var match) ||
                match.Index < cursor)
            {
                builder.Append(text, cursor, text.Length - cursor);
                break;
            }

            builder.Append(text, cursor, match.Index - cursor);
            builder.Append(replacement);
            cursor = match.Index + Math.Max(1, match.Length);
        }

        return builder.ToString();
    }

    private static bool TryFindRegex(
        string text,
        string query,
        int start,
        TextSearchOptions options,
        bool backwards,
        out TextMatch match)
    {
        match = default;
        try
        {
            var regex = BuildRegex(query, options);
            if (backwards)
            {
                var all = regex.Matches(text);
                for (var i = all.Count - 1; i >= 0; i--)
                {
                    var candidate = all[i];
                    if (candidate.Index < start)
                    {
                        match = new TextMatch(candidate.Index, candidate.Length);
                        return true;
                    }
                }

                return false;
            }

            var forward = regex.Match(text, start);
            if (!forward.Success)
            {
                return false;
            }

            match = new TextMatch(forward.Index, forward.Length);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    }

    private static Regex BuildRegex(string query, TextSearchOptions options)
    {
        var pattern = query;
        if (options.WholeWord)
        {
            pattern = @"(?<![\p{L}\p{N}_])" + pattern + @"(?![\p{L}\p{N}_])";
        }

        var regexOptions = RegexOptions.CultureInvariant;
        if (!options.MatchCase)
        {
            regexOptions |= RegexOptions.IgnoreCase;
        }

        return new Regex(pattern, regexOptions, RegexTimeout);
    }

    private static bool IsWholeWord(string text, int index, int length)
    {
        static bool IsWord(char value) => char.IsLetterOrDigit(value) || value == '_';
        var before = index > 0 && IsWord(text[index - 1]);
        var after = index + length < text.Length && IsWord(text[index + length]);
        return !before && !after;
    }
}
