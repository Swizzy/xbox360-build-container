using Spectre.Console.Cli;
using Xbox360Build.Building;

namespace Xbox360Build.Cli;

public sealed class BuildCommand : Command<BuildOptions>
{
    public override int Execute(CommandContext context, BuildOptions options, CancellationToken cancellation) => ProjectBuild.Run(options);
}
