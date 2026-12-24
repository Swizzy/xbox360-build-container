using Spectre.Console;
using Xbox360Build.Sharing;
using Xbox360Build.Terminal;

namespace Xbox360Build.Cli;

/// <summary>Shows what a leak check found.</summary>
internal static class LeakReport
{
    private const int Failure = 1;

    /// <returns>The exit code of the program.</returns>
    public static int Show(LeakCheckResult result)
    {
        foreach (var match in result.Matches)
        {
            var place = "in the folder";
            if (match.InHistory)
            {
                place = "in a commit";
            }

            Screen.Output.WriteLine($"Same as an XDK file, {place}: {match.File}", Styles.Bad);
        }

        Screen.Output.WriteLine($"XDK checksums: {result.Checksums}, files in the folder: {result.Files}, files in all commits: {result.HistoryFiles}");
        if (result.Matches.Count > 0)
        {
            Screen.Output.WriteLine($"Matches: {result.Matches.Count}", Styles.Bad);
            return Failure;
        }

        Screen.Output.WriteLine("Matches: 0", Styles.Good);
        return 0;
    }
}
