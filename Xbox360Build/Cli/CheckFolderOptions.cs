using System.ComponentModel;
using Spectre.Console.Cli;

namespace Xbox360Build.Cli;

public sealed class CheckFolderOptions : CommandSettings
{
    [CommandArgument(0, "<checksum file>")]
    [Description("The list of XDK checksums, xdk-checksums.txt in this repo.")]
    public required string ChecksumFile { get; init; }

    [CommandArgument(1, "<folder>")]
    [Description("The folder to check, with everything below it.")]
    public required string Folder { get; init; }
}
