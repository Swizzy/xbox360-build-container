using System.ComponentModel;
using Spectre.Console.Cli;

namespace Xbox360Build.Building;

public sealed class BuildOptions : CommandSettings
{
    private const string DefaultConfiguration = "Release_LTCG";

    [CommandOption("--configuration <NAME>")]
    [Description("What to build.")]
    [DefaultValue(DefaultConfiguration)]
    public string Configuration { get; init; } = DefaultConfiguration;

    /// <summary>Relative to the project folder, or null to find the only one.</summary>
    [CommandOption("--solution <FILE>")]
    [Description("Which solution, if the folder has several or it is in a folder below.")]
    public string? Solution { get; init => field = value?.Replace('\\', '/'); }

    [CommandOption("--include-disabled")]
    [Description("Also build the projects that are switched off in this configuration.")]
    public bool IncludeDisabled { get; init; }

    [CommandOption("--rebuild")]
    [Description("Run every custom build command again, also those that are up to date.")]
    public bool Rebuild { get; init; }

    /// <summary>The project folder is below the top folder of a git repo. The container cannot see that, so the scripts tell it.</summary>
    [CommandOption("--part-of-repo", IsHidden = true)]
    public bool IsPartOfRepo { get; init; }

    /// <summary>Where the full output goes, or null to keep no log.</summary>
    [CommandOption("--log <FILE>", IsHidden = true)]
    public string? LogFile { get; init; }
}
