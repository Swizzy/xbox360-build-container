using System.Text;
using Microsoft.Build.Framework;
using Xbox360Build.CommandLines;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Tasks;

/// <summary>Shared by the tasks that run one XDK tool with options from project settings.</summary>
public abstract class XboxToolTask : XboxProjectTask
{
    /// <summary>The tool's rule file in the user's XDK, such as cl.xml.</summary>
    [Required]
    public string RuleFile { get; set; } = string.Empty;

    protected override bool Run(ProjectSettings project) => Run(project, OptionRules.Load(RuleFile));

    protected abstract bool Run(ProjectSettings project, OptionRules rules);

    protected void CreateFolderFor(string setting)
    {
        // For a value that ends with a slash this is the folder itself.
        var folder = Path.GetDirectoryName(FullPath(setting));
        if (setting.Length > 0 && folder is not null)
        {
            Directory.CreateDirectory(folder);
        }
    }

    protected void WriteCommandLog(ProjectSettings project, string tool, IReadOnlyList<CommandLogEntry> entries)
    {
        var directory = FullPath(project.Property("TLogLocation"));
        CommandLog.Write(Path.Combine(directory, CommandLog.FileNameFor(tool)), entries);
    }

    /// <summary>Runs a tool with the command in a response file, one word on each line.</summary>
    protected bool RunTool(ProjectSettings project, string tool, IEnumerable<string> words)
    {
        var command = string.Join("\r\n", words);
        var directory = Directory.CreateTempSubdirectory("xbox-command").FullName;
        var responseFile = Path.Combine(directory, "command.rsp");
        File.WriteAllText(responseFile, command, Encoding.Unicode);

        LogDebug($"{tool} {command}");
        var exitCode = WineTool.Run(tool, responseFile, ProjectDirectory, ToolEnvironment(project), ReportLine);
        Directory.Delete(directory, recursive: true);

        return CheckExitCode(tool, exitCode);
    }

    /// <summary>Runs a tool that cannot read a response file.</summary>
    protected bool RunToolWithArguments(ProjectSettings project, string tool, string arguments)
    {
        LogDebug($"{tool} {arguments}");
        var exitCode = WineTool.RunWithArguments(tool, arguments, ProjectDirectory, ToolEnvironment(project), ReportLine);

        return CheckExitCode(tool, exitCode);
    }

    private bool CheckExitCode(string tool, int exitCode)
    {
        if (exitCode != 0)
        {
            LogError($"{tool} ended with exit code {exitCode}.");
            return false;
        }

        return true;
    }
}
