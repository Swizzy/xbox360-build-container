using System.ComponentModel;
using Spectre.Console.Cli;

namespace Xbox360Build.Cli;

public sealed class CheckLeaksOptions : CommandSettings
{
    [CommandArgument(0, "<checksum file>")]
    [Description("The list of XDK checksums, xdk-checksums.txt in this repo.")]
    public required string ChecksumFile { get; init; }

    [CommandArgument(1, "<git repo>")]
    [Description("The repo to check.")]
    public required string Repo { get; init; }
}
