using Spectre.Console.Cli;
using Xbox360Build.Xdk;

namespace Xbox360Build.Cli;

public sealed class InstallXdkCommand : Command<InstallXdkOptions>
{
    public override int Execute(CommandContext context, InstallXdkOptions options, CancellationToken cancellation)
    {
        XdkInstaller.Install(options.Installer, options.XdkFolder);
        return 0;
    }
}
