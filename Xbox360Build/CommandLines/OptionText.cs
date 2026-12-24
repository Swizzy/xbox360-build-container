using System.Buffers;

namespace Xbox360Build.CommandLines;

/// <summary>Quotes option values the way VS2010 does, so that command lines can be compared as text.</summary>
public static class OptionText
{
    // A value with any other character is quoted, a hyphen included.
    private static readonly SearchValues<char> NoQuotesNeeded = SearchValues.Create(@"abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789\/:._+=");

    public static string QuoteIfNeeded(string value)
    {
        if (value.AsSpan().ContainsAnyExcept(NoQuotesNeeded))
        {
            return Quote(value);
        }

        return value;
    }

    public static string Quote(string value)
    {
        var escaped = value.Replace("\"", "\\\"");
        if (escaped.EndsWith('\\') && !escaped.EndsWith(@"\\", StringComparison.Ordinal))
        {
            // A single backslash before the closing quote would escape it.
            escaped += '\\';
        }

        return $"\"{escaped}\"";
    }

    public static string TrimQuotes(string value)
    {
        const int BothQuotes = 2;
        var trimmed = value.Trim();
        if (trimmed.Length >= BothQuotes && trimmed.StartsWith('"') && trimmed.EndsWith('"'))
        {
            return trimmed[1..^1];
        }

        return trimmed;
    }
}
