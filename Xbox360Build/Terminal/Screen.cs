using Spectre.Console;

namespace Xbox360Build.Terminal;

/// <summary>What the user sees: in color on a terminal, and as plain text in a file or a pipe.</summary>
public static class Screen
{
    // The scripts set it when they run in a terminal. The container only sees a pipe.
    private const string ColorVariable = "XBOX360_BUILD_COLOR";

    // Spectre would break long lines, also in the middle of a path. The terminal does that itself.
    private const int NoLineBreaks = 100_000;

    public static IAnsiConsole Output { get; } = Create(Console.Out, IsColorWanted(Console.IsOutputRedirected));

    public static IAnsiConsole Errors { get; } = Create(Console.Error, IsColorWanted(Console.IsErrorRedirected));

    public static IAnsiConsole Create(TextWriter writer, bool useColor)
    {
        var settings = new AnsiConsoleSettings
        {
            Ansi        = AnsiSupport.No,
            ColorSystem = ColorSystemSupport.NoColors,
            Interactive = InteractionSupport.No,
            Out         = new AnsiConsoleOutput(writer),
        };

        if (useColor)
        {
            settings.Ansi = AnsiSupport.Yes;
            settings.ColorSystem = ColorSystemSupport.Standard;
        }

        var console = AnsiConsole.Create(settings);
        console.Profile.Width = NoLineBreaks;

        return console;
    }

    /// <summary>Draws the lines of the table with characters that every file and program can show, unless it is a terminal.</summary>
    public static void WriteTable(this IAnsiConsole console, Table table)
    {
        table.Border = TableBorder.Ascii;
        if (console.Profile.Capabilities.Ansi)
        {
            table.Border = TableBorder.Rounded;
        }

        console.Write(table);
    }

    private static bool IsColorWanted(bool isRedirected)
    {
        return !isRedirected || Environment.GetEnvironmentVariable(ColorVariable) == "1";
    }
}
