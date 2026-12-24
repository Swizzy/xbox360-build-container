using Spectre.Console.Cli;
using Xbox360Build.Sharing;

namespace Xbox360Build.Cli;

public sealed class CheckLeaksCommand : Command<CheckLeaksOptions>
{
    public override int Execute(CommandContext context, CheckLeaksOptions options, CancellationToken cancellation)
    {
        return LeakReport.Show(LeakCheck.CheckRepo(options.ChecksumFile, options.Repo));
    }
}
