using Microsoft.Build.Framework;
using Xbox360Build.CommandLines;
using Xbox360Build.Linking;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Tasks;

/// <summary>Links a program or DLL with the XDK linker.</summary>
public sealed class XboxLink : XboxToolTask
{
    [Required]
    public ITaskItem[] ObjectFiles { get; set; } = [];

    /// <summary>Libraries and object files of referenced projects, in link order, with full Linux paths.</summary>
    public ITaskItem[] ReferencedFiles { get; set; } = [];

    /// <summary>The import library, which projects that refer to this one link with. The linker only makes one for exports.</summary>
    [Output]
    public string LibraryFile { get; private set; } = string.Empty;

    protected override bool Run(ProjectSettings project, OptionRules rules)
    {
        var settings = project.Definition("Link");
        var inputs = ObjectFiles.Concat(ReferencedFiles).Select(item => WinePath.ToWindows(item.ItemSpec)).ToList();
        var words = LinkCommand.Create(settings, inputs, rules);
        var inputNames = CommandLog.JoinInputs(inputs.Select(path => CommandLog.InputName(FullPath(path))));
        WriteCommandLog(project, "link", [new CommandLogEntry(inputNames, string.Join(' ', words))]);

        foreach (var setting in new[] { "OutputFile", "ProgramDatabaseFile", "ImportLibrary", "MapFileName" })
        {
            CreateFolderFor(settings.GetValueOrDefault(setting, string.Empty));
        }

        if (!RunTool(project, "link.exe", words))
        {
            return false;
        }

        var importLibrary = settings.GetValueOrDefault("ImportLibrary", string.Empty);
        if (importLibrary.Length > 0 && File.Exists(FullPath(importLibrary)))
        {
            LibraryFile = FullPath(importLibrary);
        }

        LogInformation($"  Created {FullPath(settings["OutputFile"])}");
        return true;
    }
}
