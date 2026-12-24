using Spectre.Console.Cli;
using Xbox360Build.LinuxCommands;

namespace Xbox360Build.Cli;

public sealed class LinuxProgramCommand : Command<LinuxProgramOptions>
{
    public override int Execute(CommandContext context, LinuxProgramOptions options, CancellationToken cancellation)
    {
        return LinuxCommand.Run(options.ArgumentsFile);
    }
}
