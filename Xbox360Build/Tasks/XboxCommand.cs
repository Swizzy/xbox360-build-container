using Microsoft.Build.Framework;
using Xbox360Build.CommandLines;
using Xbox360Build.Commands;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Tasks;

/// <summary>Runs the commands that a project adds to the build, as VS2010 does.</summary>
public sealed class XboxCommand : XboxProjectTask
{
    /// <summary>The MSBuild property that the targets hand on to <see cref="Rebuild"/>.</summary>
    public const string RebuildProperty = "XboxRebuild";

    private const string FileCommands = "CustomBuild";
    private const string StepCommand = "CustomBuildStep";

    // VS2010 links these automatically when a command makes them. Nothing here does that yet.
    private static readonly string[] LinkedExtensions = [".obj", ".lib", ".res", ".rsc"];

    /// <summary>PreBuildEvent, PreLinkEvent, PostBuildEvent, CustomBuildStep, or CustomBuild for the commands of single files.</summary>
    [Required]
    public string Kind { get; set; } = string.Empty;

    /// <summary>Also run the commands that are up to date.</summary>
    public bool Rebuild { get; set; }

    protected override bool Run(ProjectSettings project)
    {
        switch (Kind)
        {
            case FileCommands:
                return RunFileCommands(project);
            case StepCommand:
                return RunStep(project);
            default:
                var settings = project.Definition(Kind);
                var command = CommandText.Translate(settings.GetValueOrDefault("Command", string.Empty));
                var message = settings.GetValueOrDefault("Message", string.Empty);

                return RunCommand(project, command, message);
        }
    }

    private bool RunFileCommands(ProjectSettings project)
    {
        var builds = project.Items(FileCommands)
                            .Where(item => !IsTrue(item.Settings.GetValueOrDefault("ExcludedFromBuild", string.Empty)))
                            .Select(item => (Item: item, Build: CustomBuild.Create(item, ProjectDirectory)))
                            .Where(entry => entry.Build.Command.Length > 0 && CheckOutputs(entry.Build, entry.Item))
                            .Select(entry => entry.Build)
                            .ToList();

        if (Log.HasLoggedErrors)
        {
            return false;
        }

        var logFile = Path.Combine(FullPath(project.Property("TLogLocation")), CommandLog.FileNameFor("custombuild"));
        IReadOnlyList<CommandLogEntry> lastBuild = [];
        if (File.Exists(logFile))
        {
            lastBuild = CommandLog.Read(logFile);
        }

        var finished = new List<CommandLogEntry>();
        foreach (var build in builds)
        {
            if (!Rebuild && build.IsUpToDate(lastBuild))
            {
                LogInformation($"  Up to date: {build.Path}");
            }
            else
            {
                LogInformation($"  Custom build of {build.Path}");
                CreateFoldersOf(build.Outputs);
                if (!RunCommand(project, build.Command, build.Message))
                {
                    // Without its line in the log, the command runs again in the next build.
                    CommandLog.Write(logFile, finished);
                    return false;
                }
            }

            finished.Add(build.LogEntry);
        }

        if (finished.Count > 0)
        {
            CommandLog.Write(logFile, finished);
        }

        return true;
    }

    private bool CheckOutputs(CustomBuild build, ProjectItemSettings item)
    {
        if (build.Outputs.Count == 0)
        {
            LogWarning($"The custom build of {build.Path} is skipped, because it names no outputs.");
            return false;
        }

        var linked = build.Outputs.FirstOrDefault(output => LinkedExtensions.Contains(Path.GetExtension(output), StringComparer.OrdinalIgnoreCase));
        if (linked is not null && !string.Equals(item.Settings.GetValueOrDefault("LinkObjects"), "false", StringComparison.OrdinalIgnoreCase))
        {
            LogError($"The custom build of {build.Path} makes {Path.GetFileName(linked)}, which VS2010 adds to the link. That is not supported yet.");
            return false;
        }

        return true;
    }

    private bool RunStep(ProjectSettings project)
    {
        var settings = project.Definition(StepCommand);
        var command = CommandText.Translate(settings.GetValueOrDefault("Command", string.Empty));
        if (string.IsNullOrWhiteSpace(command))
        {
            return true;
        }

        var outputs = CustomBuild.Files(settings.GetValueOrDefault("Outputs", string.Empty), ProjectDirectory);
        var inputs = CustomBuild.Files(settings.GetValueOrDefault("Inputs", string.Empty), ProjectDirectory);
        if (outputs.Count == 0)
        {
            LogWarning("The project's custom build step is skipped, because it names no outputs.");
            return true;
        }

        if (!Rebuild && CustomBuild.AreNewer(outputs, [.. inputs, ProjectFile]))
        {
            LogInformation("  Up to date: custom build step");
            return true;
        }

        CreateFoldersOf(outputs);
        return RunCommand(project, command, settings.GetValueOrDefault("Message", string.Empty));
    }

    private bool RunCommand(ProjectSettings project, string command, string message)
    {
        if (string.IsNullOrWhiteSpace(command))
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(message))
        {
            LogInformation($"  {message.Trim()}");
        }

        LogInformation(command);

        var script = CommandScript.Create(command);
        var programFolders = ProgramFolders(project);
        var environment = ToolEnvironment(project);

        var exitCode = WineTool.RunCommands(script, ProjectDirectory, programFolders, environment, ReportLine);
        if (exitCode != 0)
        {
            LogInformation($"  Failed command:\n{command.Trim()}");
            LogError($"The {Kind} command ended with exit code {exitCode}.");

            return false;
        }

        return true;
    }

    /// <summary>Gives the folders in the project's ExecutablePath that exist here. The others belong to Visual Studio or Windows.</summary>
    private IEnumerable<string> ProgramFolders(ProjectSettings project)
    {
        return project.Property("ExecutablePath")
                      .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                      .Select(WinePath.ToWindows)
                      .Where(folder => folder.StartsWith(WinePath.WindowsProject, StringComparison.OrdinalIgnoreCase))
                      .Where(folder => Directory.Exists(LinuxFile.Find(FullPath(folder))));
    }

    private static void CreateFoldersOf(IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            Directory.CreateDirectory(LinuxFile.Find(Path.GetDirectoryName(file)!));
        }
    }

    private static bool IsTrue(string value) => string.Equals(value.Trim(), "true", StringComparison.OrdinalIgnoreCase);
}
