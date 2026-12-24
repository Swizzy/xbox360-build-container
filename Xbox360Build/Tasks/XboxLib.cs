using Microsoft.Build.Framework;
using Xbox360Build.CommandLines;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Tasks;

/// <summary>Puts object files into a static library with the XDK librarian.</summary>
public sealed class XboxLib : XboxToolTask
{
    [Required]
    public ITaskItem[] ObjectFiles { get; set; } = [];

    /// <summary>The library's full Linux path.</summary>
    [Output]
    public string LibraryFile { get; private set; } = string.Empty;

    protected override bool Run(ProjectSettings project, OptionRules rules)
    {
        var settings = project.Definition("Lib");
        var objects = ObjectFiles.Select(item => WinePath.ToWindows(item.ItemSpec)).ToList();
        List<string> words = [.. rules.Format(settings), .. objects.Select(OptionText.QuoteIfNeeded)];
        var inputs = CommandLog.JoinInputs(objects.Select(path => CommandLog.InputName(FullPath(path))));
        WriteCommandLog(project, "lib", [new CommandLogEntry(inputs, string.Join(' ', words))]);

        var outputFile = settings["OutputFile"];
        CreateFolderFor(outputFile);
        if (!RunTool(project, "lib.exe", words))
        {
            return false;
        }

        LibraryFile = FullPath(outputFile);
        LogInformation($"  Created {LibraryFile}");

        return true;
    }
}
