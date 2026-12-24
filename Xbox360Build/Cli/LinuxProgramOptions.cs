using Spectre.Console.Cli;

namespace Xbox360Build.Cli;

public sealed class LinuxProgramOptions : CommandSettings
{
    [CommandArgument(0, "<arguments file>")]
    public required string ArgumentsFile { get; init; }
}
