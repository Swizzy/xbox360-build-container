using Microsoft.Build.Framework;
using Xbox360Build.CommandLines;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Tasks;

/// <summary>
/// Shared by all tasks. They read the settings from the project themselves, because items from the running
/// build may have changed slashes.
/// </summary>
public abstract class XboxProjectTask : Microsoft.Build.Utilities.Task
{
    [Required]
    public string ProjectFile { get; set; } = string.Empty;

    protected string ProjectDirectory => Path.GetDirectoryName(ProjectFile)!;

    public override bool Execute()
    {
        try
        {
            var globalProperties = new Dictionary<string, string>(((IBuildEngine6)BuildEngine).GetGlobalProperties());
            return Run(ProjectSettings.Load(ProjectFile, globalProperties)) && !Log.HasLoggedErrors;
        }
        catch (Exception error) when (error is UnknownSettingException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            LogError(error.Message);
            return false;
        }
    }

    protected abstract bool Run(ProjectSettings project);

    /// <summary>Gives the full Linux path of a file the project names relative to its own folder.</summary>
    protected string FullPath(string path) => WinePath.ToLinux(path, ProjectDirectory);

    protected static Dictionary<string, string> ToolEnvironment(ProjectSettings project)
    {
        return new Dictionary<string, string>
        {
            ["INCLUDE"] = ToWindowsList(project.Property("IncludePath")),
            ["LIB"]     = ToWindowsList(project.Property("LibraryPath")),
        };
    }

    private static string ToWindowsList(string paths)
    {
        return string.Join(';', paths.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                                     .Select(WinePath.ToWindows));
    }

    protected void LogInformation(string message) => Log.LogMessage(MessageImportance.High, message);

    /// <summary>Logs details that the log file leaves out.</summary>
    protected void LogDebug(string message) => Log.LogMessage(MessageImportance.Low, message);

    protected void LogWarning(string message) => Log.LogWarning(message);

    /// <summary>Logs an error, which also makes the build fail.</summary>
    protected void LogError(string message) => Log.LogError(message);

    /// <summary>Logs a line of a tool's output.</summary>
    protected void ReportLine(string line)
    {
        if (line.Length > 0)
        {
            // Lines in the form of a compiler error or warning are logged as such.
            Log.LogMessageFromText(line, MessageImportance.High);
        }
    }
}
