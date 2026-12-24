using System.ComponentModel;
using Spectre.Console.Cli;

namespace Xbox360Build.Cli;

public sealed class WriteChecksumsOptions : CommandSettings
{
    [CommandArgument(0, "<xdk folder>")]
    [Description("The folder with the XDK's files.")]
    public required string XdkFolder { get; init; }

    [CommandArgument(1, "<checksum file>")]
    [Description("The list to write.")]
    public required string ChecksumFile { get; init; }
}
