using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using Xbox360Build.CommandLines;
using Xbox360Build.Compiling;
using Xbox360Build.Projects;

namespace Xbox360Build.Tasks;

/// <summary>Compiles a project's sources with the XDK compiler.</summary>
public sealed class XboxCompile : XboxToolTask
{
    private const string AlwaysUsedOption = "/c";

    // The compiler writes its own name, spelled like this in VS2010, into the debug information.
    private const string Compiler = "CL.exe";

    /// <summary>The object files in project order, which is the order VS2010 passes them on in.</summary>
    [Output]
    public ITaskItem[] ObjectFiles { get; private set; } = [];

    /// <summary>The same files with full Linux paths, for projects that link this one's objects.</summary>
    [Output]
    public ITaskItem[] FullPathObjectFiles { get; private set; } = [];

    protected override bool Run(ProjectSettings project, OptionRules rules)
    {
        var sources = CompileSource.All(project).ToList();
        if (sources.Count == 0)
        {
            // A project can consist of commands only. VS2010 then writes no command log either.
            return true;
        }

        var groups = CompilePlan.Create(sources, rules);
        foreach (var output in sources.SelectMany(OutputsOf).Distinct())
        {
            CreateFolderFor(output);
        }

        var log = new List<CommandLogEntry>();
        foreach (var group in groups)
        {
            var options = string.Join(' ', group.Options.Prepend(AlwaysUsedOption));
            log.AddRange(group.Sources.Select(source => CommandLog.InputName(FullPath(source)))
                                      .Select(source => new CommandLogEntry(source, $"{options} {source}")));
        }

        WriteCommandLog(project, "cl", log);

        for (var index = 0; index < groups.Count; index++)
        {
            var group = groups[index];
            LogInformation($"  Compiling {group.Sources.Count} files (compiler call {index + 1} of {groups.Count})");

            var files = group.Sources.Select(OptionText.QuoteIfNeeded);
            var command = group.Options.Prepend(AlwaysUsedOption).Concat(files);
            if (!RunTool(project, Compiler, command))
            {
                return false;
            }
        }

        ObjectFiles = sources.Select(source => new TaskItem(source.ObjectFile)).ToArray<ITaskItem>();
        FullPathObjectFiles = sources.Select(source => new TaskItem(FullPath(source.ObjectFile))).ToArray<ITaskItem>();

        return true;
    }

    private static string[] OutputsOf(CompileSource source)
    {
        return [source.ObjectFile, source.Setting("ProgramDataBaseFileName"), source.Setting("PrecompiledHeaderOutputFile")];
    }
}
