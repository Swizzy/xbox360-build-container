using Spectre.Console.Cli;
using Xbox360Build.Sharing;

namespace Xbox360Build.Cli;

public sealed class CheckFolderCommand : Command<CheckFolderOptions>
{
    public override int Execute(CommandContext context, CheckFolderOptions options, CancellationToken cancellation)
    {
        return LeakReport.Show(LeakCheck.CheckFolder(options.ChecksumFile, options.Folder));
    }
}
