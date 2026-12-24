using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Build.Construction;
using Microsoft.Build.Evaluation;
using Xbox360Build.Wine;

namespace Xbox360Build.Projects;

/// <summary>
/// Reads a project's settings with the slashes the project wrote. On Linux MSBuild turns some backslashes into
/// slashes, depending on which folders happen to exist, and the compiler writes such paths into its output.
/// </summary>
public sealed partial class ProjectSettings
{
    private const string EscapedBackslash = "%5C";

    // Stand around the name of a file name part, such as %(Filename), until the item's own path is known.
    private const char PartStart = '\uE000';
    private const char PartEnd = '\uE001';
    private const int RootLength = 3;

    private readonly Project _project;

    private ProjectSettings(Project project) => _project = project;

    public static ProjectSettings Load(string projectFile, IDictionary<string, string> globalProperties)
    {
        // A collection of its own, so that the changes below stay in memory and out of the running build.
        var collection = new ProjectCollection(globalProperties);
        var project = new Project(projectFile, globalProperties: null, toolsVersion: null, collection);
        var escaped = new HashSet<ProjectRootElement>();

        while (true)
        {
            // Another round when the changes led to another import.
            var files = project.Imports.Select(import => import.ImportedProject)
                                       .Append(project.Xml)
                                       .Where(escaped.Add)
                                       .ToList();

            if (files.Count == 0)
            {
                return new ProjectSettings(project);
            }

            files.ForEach(EscapeBackslashes);
            project.ReevaluateIfNecessary();
        }
    }

    /// <summary>
    /// Reads a project that may need files this container does not have, such as one for Windows. Good enough to
    /// see which files it uses, but its slashes are not kept.
    /// </summary>
    public static ProjectSettings LoadIncomplete(string projectFile, IDictionary<string, string> globalProperties)
    {
        const ProjectLoadSettings Settings = ProjectLoadSettings.IgnoreMissingImports
                                           | ProjectLoadSettings.IgnoreInvalidImports
                                           | ProjectLoadSettings.IgnoreEmptyImports;

        var collection = new ProjectCollection(globalProperties);
        return new ProjectSettings(new Project(projectFile, globalProperties: null, toolsVersion: null, collection, Settings));
    }

    /// <summary>The project file and every file it imports.</summary>
    public IEnumerable<string> Files => _project.Imports.Select(import => import.ImportedProject.FullPath).Append(_project.FullPath);

    /// <summary>The project file's folder.</summary>
    public string Folder => _project.DirectoryPath;

    /// <summary>The types of its items, such as ClCompile.</summary>
    public IEnumerable<string> ItemTypes => _project.ItemTypes;

    /// <summary>Gives the full Linux path of a file the project names relative to its own folder.</summary>
    public string FullPath(string path) => WinePath.ToLinux(path, Folder);

    public string Property(string name) => _project.GetPropertyValue(name);

    public IReadOnlyList<ProjectItemSettings> Items(string type)
    {
        return _project.GetItems(type)
                       .Select(ReadItem)
                       .ToList();
    }

    /// <summary>Gives the settings from ItemDefinitionGroup, for tools that have no items in a project.</summary>
    public IReadOnlyDictionary<string, string> Definition(string type)
    {
        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (_project.ItemDefinitions.TryGetValue(type, out var definition))
        {
            foreach (var metadata in definition.Metadata)
            {
                settings[metadata.Name] = FillFileNameParts(metadata.EvaluatedValue, file: null);
            }
        }

        return settings;
    }

    private ProjectItemSettings ReadItem(ProjectItem item)
    {
        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var metadata in item.Metadata)
        {
            settings.Add(metadata.Name, FillFileNameParts(metadata.EvaluatedValue, item.EvaluatedInclude));
        }

        return new ProjectItemSettings(item.EvaluatedInclude, settings);
    }

    /// <summary>
    /// Keeps MSBuild from filling in %(Filename) and the like: on Linux it does not see a backslash as the end
    /// of a folder's name, and it gives Linux paths.
    /// </summary>
    private static string MarkFileNameParts(string value)
    {
        return FileNamePart().Replace(value, match => $"{PartStart}{match.Groups[1].Value}{PartEnd}");
    }

    private string FillFileNameParts(string value, string? file)
    {
        return MarkedPart().Replace(value, match =>
        {
            // Settings outside an item have no file.
            if (file is null)
            {
                return string.Empty;
            }

            return FileNamePartOf(file, match.Groups[1].Value);
        });
    }

    private string FileNamePartOf(string file, string part)
    {
        var fullPath = WinePath.ToWindows(FullPath(file));
        var nameStart = fullPath.LastIndexOf('\\') + 1;
        var extension = Path.GetExtension(fullPath[nameStart..]);

        return part.ToLowerInvariant() switch
        {
            "fullpath"    => fullPath,
            "rootdir"     => fullPath[..RootLength],
            "directory"   => fullPath[RootLength..nameStart],
            "filename"    => fullPath[nameStart..^extension.Length],
            "extension"   => extension,
            "relativedir" => file[..(file.LastIndexOfAny(['\\', '/']) + 1)],
            _             => file,
        };
    }

    private static void EscapeBackslashes(ProjectRootElement file)
    {
        foreach (var property in file.Properties)
        {
            property.Value = Escape(property.Value);
        }

        foreach (var item in file.Items.Where(item => item.Include.Length > 0))
        {
            item.Include = Escape(item.Include);
        }

        foreach (var metadata in file.AllChildren.OfType<ProjectMetadataElement>())
        {
            metadata.Value = Escape(MarkFileNameParts(metadata.Value));
        }
    }

    /// <summary>Escapes backslashes, except inside $(...) where they are part of an expression.</summary>
    private static string Escape(string text)
    {
        var result = new StringBuilder();
        var depth = 0;

        for (var index = 0; index < text.Length; index++)
        {
            var character = text[index];
            if (depth > 0 && character == '(')
            {
                depth++;
            }
            else if (depth > 0 && character == ')')
            {
                depth--;
            }
            else if (depth == 0 && character == '(' && index > 0 && text[index - 1] == '$')
            {
                depth = 1;
            }

            if (depth == 0 && character == '\\')
            {
                result.Append(EscapedBackslash);
            }
            else
            {
                result.Append(character);
            }
        }

        return result.ToString();
    }

    [GeneratedRegex(@"%\(\s*(?:\w+\.)?(FullPath|RootDir|Directory|Filename|Extension|RelativeDir|Identity)\s*\)", RegexOptions.IgnoreCase)]
    private static partial Regex FileNamePart();

    [GeneratedRegex("\uE000(\\w+)\uE001")]
    private static partial Regex MarkedPart();
}
