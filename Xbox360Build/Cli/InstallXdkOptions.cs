using System.ComponentModel;
using Spectre.Console.Cli;

namespace Xbox360Build.Cli;

public sealed class InstallXdkOptions : CommandSettings
{
    [CommandArgument(0, "<installer>")]
    [Description("The XDK's setup program.")]
    public required string Installer { get; init; }

    [CommandArgument(1, "<xdk folder>")]
    [Description("The folder that gets the XDK's files. It must be empty.")]
    public required string XdkFolder { get; init; }
}
