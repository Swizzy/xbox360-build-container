using System.Diagnostics;
using Xbox360Build.Wine;

namespace Xbox360Build.LinuxCommands;

/// <summary>Runs a powershell.exe command line with PowerShell for Linux.</summary>
public static class PowerShellCommand
{
    public const string Name = "powershell";

    private const string LinuxProgram = "/opt/powershell/pwsh";
    private const string CommandOption = "-Command";
    private const int DriveLength = 3;

    // Options that are followed by a value. PowerShell accepts shortened names and the aliases given here.
    private static readonly string[] OptionsWithValue =
    [
        "executionpolicy",
        "ep",
        "inputformat",
        "if",
        "outputformat",
        "of",
        "windowstyle",
        "configurationname",
        "psconsolefile",
    ];

    public static int Run(IReadOnlyList<string> arguments, string directory)
    {
        var start = new ProcessStartInfo(LinuxProgram, Translate(arguments, directory)) { WorkingDirectory = directory };
        using var process = Process.Start(start)!;
        process.WaitForExit();

        return process.ExitCode;
    }

    /// <summary>
    /// Changes what PowerShell for Linux would read differently: paths, the case of the script's name, a command
    /// without -Command, and -Version, which only shows the version there.
    /// </summary>
    public static IReadOnlyList<string> Translate(IReadOnlyList<string> arguments, string directory)
    {
        var result = new List<string>();
        var index = 0;

        while (index < arguments.Count)
        {
            var argument = arguments[index];
            var option = argument.TrimStart('-', '/').ToLowerInvariant();
            if (!argument.StartsWith('-') && !argument.StartsWith('/'))
            {
                return [.. result, CommandOption, .. arguments.Skip(index)];
            }

            if (Matches(option, "file"))
            {
                result.Add(argument);
                if (index + 1 < arguments.Count)
                {
                    var script = Path.GetFullPath(WinePath.ToLinux(arguments[index + 1]), directory);
                    result.Add(LinuxFile.Find(script));
                }

                return [.. result, .. arguments.Skip(index + 2).Select(TranslatePath)];
            }

            if (Matches(option, "command") || option is "encodedcommand" or "enc" or "e" or "ec")
            {
                return [.. result, .. arguments.Skip(index)];
            }

            if (Matches(option, "version"))
            {
                index += 2;
                continue;
            }

            result.Add(argument);
            index++;
            if (index < arguments.Count && OptionsWithValue.Any(name => Matches(option, name)))
            {
                result.Add(arguments[index]);
                index++;
            }
        }

        return result;
    }

    private static bool Matches(string option, string name)
    {
        return option.Length > 0 && name.StartsWith(option, StringComparison.Ordinal);
    }

    private static string TranslatePath(string argument)
    {
        var isFullPath = argument.Length >= DriveLength
                      && char.IsAsciiLetter(argument[0])
                      && argument[1] == ':'
                      && argument[2] is '\\' or '/';

        if (!isFullPath)
        {
            return argument;
        }

        return LinuxFile.Find(WinePath.ToLinux(argument));
    }
}
