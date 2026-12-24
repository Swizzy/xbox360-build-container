using System.Text;
using System.Text.RegularExpressions;
using Xbox360Build.Wine;

namespace Xbox360Build.Commands;

/// <summary>Gives the paths in a project's command their Windows form. MSBuild fills in Linux paths.</summary>
public static partial class CommandText
{
    private const string ProjectRoot = "/src";

    /// <summary>
    /// Converts each path that starts with the project folder and leaves everything else as it is. The folder's
    /// name alone, without quotes, is not converted: it could be an option of the program.
    /// </summary>
    public static string Translate(string command)
    {
        var result = new StringBuilder();
        var isQuoted = false;
        var wordStart = 0;
        var index = 0;

        while (index < command.Length)
        {
            var character = command[index];
            if (IsProjectPath(command, index, isQuoted) && StartsPath(command[wordStart..index]))
            {
                var end = FindEnd(command, index, isQuoted);
                result.Append(WinePath.ToWindows(command[index..end]));
                index = end;
                continue;
            }

            if (character == '"')
            {
                isQuoted = !isQuoted;
            }
            else if (character == '\n')
            {
                // A quote that is left open ends with its line.
                isQuoted = false;
            }

            if (EndsPath(character, isQuoted))
            {
                wordStart = index + 1;
            }

            result.Append(character);
            index++;
        }

        return result.ToString();
    }

    private static bool IsProjectPath(string command, int index, bool isQuoted)
    {
        if (string.CompareOrdinal(command, index, ProjectRoot, 0, ProjectRoot.Length) != 0)
        {
            return false;
        }

        var next = index + ProjectRoot.Length;
        if (next == command.Length)
        {
            return index == 0;
        }

        return command[next] is '/' or '\\' || (isQuoted && command[next] == '"');
    }

    /// <summary>Tells if a path can start after this part of a word: at its start, or after an option such as /Fo or /def:.</summary>
    private static bool StartsPath(string wordBefore)
    {
        return wordBefore.Length == 0 || wordBefore[^1] == '=' || OptionName().IsMatch(wordBefore);
    }

    private static int FindEnd(string command, int start, bool isQuoted)
    {
        var end = start;
        while (end < command.Length && !EndsPath(command[end], isQuoted))
        {
            end++;
        }

        return end;
    }

    private static bool EndsPath(char character, bool isQuoted)
    {
        if (character is '"' or '\r' or '\n' or ';')
        {
            return true;
        }

        return !isQuoted && (char.IsWhiteSpace(character) || character is ',' or '&' or '|' or '<' or '>' or '(' or ')');
    }

    [GeneratedRegex("^[/-][A-Za-z]+:?$")]
    private static partial Regex OptionName();
}
