using Xbox360Build.Commands;
using Xbox360Build.Compiling;
using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Clearing;

/// <summary>Takes the full paths of the files that a project writes and reads from its settings.</summary>
public static class ProjectFiles
{
    private const string Library = "StaticLibrary";
    private const string Commands = "Utility";
    private const string FileCommands = "CustomBuild";
    private const string StepCommand = "CustomBuildStep";

    // Inputs that are settings and not items of the project.
    private static readonly (string Tool, string Setting)[] InputSettings =
    [
        ("ClCompile", "ForcedIncludeFiles"),
        ("Link", "ModuleDefinitionFile"),
        ("ImageXex", "ConfigurationFile"),
        (StepCommand, "Inputs"),
    ];

    /// <summary>
    /// Gives the files that the compiler, linker and other tools write with these settings. A file next to them
    /// that the settings do not ask for, such as a .map without GenerateMapFile, can be the user's own.
    /// </summary>
    public static IEnumerable<string> Outputs(ProjectSettings project)
    {
        var type = project.Property("ConfigurationType");
        if (type == Commands)
        {
            return [];
        }

        var files = CompileSource.All(project).SelectMany(CompilerOutputs);
        if (type == Library)
        {
            files = files.Append(Setting(project.Definition("Lib"), "OutputFile"));
        }
        else
        {
            files = files.Concat(LinkerOutputs(project)).Append(Setting(project.Definition("ImageXex"), "ImageXexOutput"));
        }

        return files.Where(file => file.Length > 0 && file[^1] is not ('\\' or '/')).Select(project.FullPath).Distinct();
    }

    /// <summary>Gives the files that the project's own build commands write.</summary>
    public static IEnumerable<string> CommandOutputs(ProjectSettings project)
    {
        var files = project.Items(FileCommands)
                           .Where(item => !IsTrue(item.Settings, "ExcludedFromBuild"))
                           .Select(item => CustomBuild.Create(item, project.Folder))
                           .Where(build => build.Command.Length > 0)
                           .SelectMany(build => build.Outputs);

        var step = project.Definition(StepCommand);
        if (Setting(step, "Command").Length > 0)
        {
            files = files.Concat(CustomBuild.Files(Setting(step, "Outputs"), project.Folder));
        }

        return files;
    }

    /// <summary>Gives everything the project names as its content or as an input, and the project's own files.</summary>
    public static IEnumerable<string> Inputs(ProjectSettings project)
    {
        var items = project.ItemTypes.SelectMany(project.Items).Select(item => project.FullPath(item.Path));
        var commandInputs = project.Items(FileCommands)
                                   .SelectMany(item => CustomBuild.Files(Setting(item.Settings, "AdditionalInputs"), project.Folder));
        var settings = InputSettings.SelectMany(input => CustomBuild.Files(Setting(project.Definition(input.Tool), input.Setting), project.Folder));

        return items.Concat(commandInputs).Concat(settings).Concat(project.Files);
    }

    private static IEnumerable<string> CompilerOutputs(CompileSource source)
    {
        yield return source.ObjectFile;

        var database = source.Setting("ProgramDataBaseFileName");
        var format = source.Setting("DebugInformationFormat");
        var hasEditDatabase = format.Equals("EditAndContinue", StringComparison.OrdinalIgnoreCase);
        if (hasEditDatabase || format.Equals("ProgramDatabase", StringComparison.OrdinalIgnoreCase))
        {
            yield return database;
        }

        if (hasEditDatabase || IsTrue(source.Settings, "MinimalRebuild"))
        {
            yield return Path.ChangeExtension(database, ".idb");
        }

        if (source.Setting("PrecompiledHeader").Equals("Create", StringComparison.OrdinalIgnoreCase))
        {
            yield return source.Setting("PrecompiledHeaderOutputFile");
        }
    }

    private static IEnumerable<string> LinkerOutputs(ProjectSettings project)
    {
        var settings = project.Definition("Link");
        var program = Setting(settings, "OutputFile");
        yield return program;

        if (IsTrue(settings, "GenerateDebugInformation"))
        {
            yield return Setting(settings, "ProgramDatabaseFile");
        }

        if (IsTrue(settings, "LinkIncremental"))
        {
            yield return Path.ChangeExtension(program, ".ilk");
        }

        if (IsTrue(settings, "GenerateMapFile"))
        {
            var map = Setting(settings, "MapFileName");
            if (map.Length == 0)
            {
                map = Path.ChangeExtension(program, ".map");
            }

            yield return map;
        }

        // Every project has a name for an import library, but the linker makes one only for a program with exports.
        // It then always writes an .exp file too, so a library without one is not the linker's.
        var library = Setting(settings, "ImportLibrary");
        var exports = Path.ChangeExtension(library, ".exp");
        if (library.Length > 0 && File.Exists(LinuxFile.Find(project.FullPath(exports))))
        {
            yield return library;
            yield return exports;
        }
    }

    private static string Setting(IReadOnlyDictionary<string, string> settings, string name)
    {
        return settings.GetValueOrDefault(name, string.Empty).Trim();
    }

    private static bool IsTrue(IReadOnlyDictionary<string, string> settings, string name)
    {
        return Setting(settings, name).Equals("true", StringComparison.OrdinalIgnoreCase);
    }
}
