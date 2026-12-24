using Xbox360Build.CommandLines;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Commands;

/// <summary>A project file with its own build command.</summary>
/// <param name="Path">The file as the project writes it.</param>
/// <param name="Inputs">Full Linux paths of the file itself and of its additional inputs.</param>
/// <param name="Outputs">Full Linux paths.</param>
/// <param name="LogEntry">What the command log records for this file.</param>
public sealed record CustomBuild(string Path,
                                 string Command,
                                 string Message,
                                 IReadOnlyList<string> Inputs,
                                 IReadOnlyList<string> Outputs,
                                 CommandLogEntry LogEntry)
{
    public static CustomBuild Create(ProjectItemSettings item, string projectDirectory)
    {
        var command = CommandText.Translate(Setting(item, "Command")).ReplaceLineEndings("\n").Trim();
        var source = WinePath.ToLinux(item.Path, projectDirectory);
        var message = Setting(item, "Message").Trim();

        var additionalInputs = Files(Setting(item, "AdditionalInputs"), projectDirectory);
        var outputs = Files(Setting(item, "Outputs"), projectDirectory);

        var logEntry = new CommandLogEntry(CommandLog.InputName(source), command);

        return new CustomBuild(item.Path, command, message, [source, .. additionalInputs], outputs, logEntry);
    }

    /// <summary>Gives the full Linux paths in a list with semicolons.</summary>
    public static IReadOnlyList<string> Files(string list, string projectDirectory)
    {
        return list.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                   .Select(path => WinePath.ToLinux(path, projectDirectory))
                   .ToList();
    }

    /// <summary>Tells if the last build ran the same command and no input has changed since.</summary>
    public bool IsUpToDate(IReadOnlyList<CommandLogEntry> lastBuild)
    {
        return lastBuild.Contains(LogEntry) && AreNewer(Outputs, Inputs);
    }

    /// <summary>Tells if all files exist and no output is older than an input.</summary>
    public static bool AreNewer(IReadOnlyList<string> outputs, IReadOnlyList<string> inputs)
    {
        var outputFiles = outputs.Select(LinuxFile.Find).ToList();
        var inputFiles = inputs.Select(LinuxFile.Find).ToList();
        if (outputFiles.Count == 0 || !outputFiles.Concat(inputFiles).All(System.IO.Path.Exists))
        {
            return false;
        }

        var newestInput = inputFiles.Select(File.GetLastWriteTimeUtc).DefaultIfEmpty().Max();
        return outputFiles.Select(File.GetLastWriteTimeUtc).All(output => output >= AsExactAs(output, newestInput));
    }

    /// <summary>
    /// A command that copies a file also copies its time, but Docker Desktop cuts off the fraction of a second then.
    /// The copy would look older than its source forever.
    /// </summary>
    private static DateTime AsExactAs(DateTime output, DateTime input)
    {
        if (output.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            return input;
        }

        return input.AddTicks(-(input.Ticks % TimeSpan.TicksPerSecond));
    }

    private static string Setting(ProjectItemSettings item, string name)
    {
        return item.Settings.GetValueOrDefault(name, string.Empty);
    }
}
