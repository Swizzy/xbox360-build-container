using System.Text;
using Spectre.Console;
using Xbox360Build.Terminal;

namespace Xbox360Build.Building;

/// <summary>Writes the build command's own messages to the screen and to the log file.</summary>
public sealed class BuildOutput(string? logFile, DateTime started)
{
    private const int TotalSteps = 3;

    private int _step;

    public void Step(string message)
    {
        _step++;
        Line($"Step {_step}/{TotalSteps} [{ElapsedTime.Format(DateTime.UtcNow - started)}]: {message}", Styles.Step);
    }

    public void Detail(string message, Style? style = null) => Line($"  {message}", style);

    public void Line(string message, Style? style = null)
    {
        Screen.Output.WriteLine(message, style);
        LogOnly(message);
    }

    public void Table(Table table)
    {
        Screen.Output.WriteTable(table);

        using var text = new StringWriter();
        Screen.Create(text, useColor: false).WriteTable(table);
        LogOnly(text.ToString().TrimEnd());
    }

    public void LogOnly(string message)
    {
        if (logFile is not null)
        {
            // Opened each time, because MSBuild writes to the same file in between.
            File.AppendAllText(logFile, $"{message}\n", new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }
    }
}
