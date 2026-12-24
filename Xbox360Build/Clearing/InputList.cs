using System.Text;
using Microsoft.Build.Exceptions;
using Xbox360Build.Projects;

namespace Xbox360Build.Clearing;

/// <summary>The sources and other inputs of all projects in a solution, also of those that are not built.</summary>
public sealed class InputList
{
    private readonly Dictionary<string, string> _userByFile = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<(string Project, string Text)> _unreadable = [];

    public void Add(string projectName, string projectFile, IDictionary<string, string> globalProperties)
    {
        _userByFile.TryAdd(projectFile, projectName);
        try
        {
            foreach (var file in ProjectFiles.Inputs(ProjectSettings.LoadIncomplete(projectFile, globalProperties)))
            {
                _userByFile.TryAdd(file, projectName);
            }
        }
        catch (InvalidProjectFileException)
        {
            // Another kind of project, such as one from before VS2010. Every file name in its text counts as an
            // input, in both encodings that such files use.
            var content = File.ReadAllBytes(projectFile);
            _unreadable.Add((projectName, Encoding.UTF8.GetString(content) + Encoding.Latin1.GetString(content)));
        }
    }

    /// <summary>Gives the name of a project that uses a file, or null.</summary>
    /// <param name="file">A full Linux path, in any mix of upper and lower case.</param>
    public string? FindUser(string file)
    {
        if (_userByFile.TryGetValue(file, out var project))
        {
            return project;
        }

        return _unreadable.Find(other => other.Text.Contains(Path.GetFileName(file), StringComparison.OrdinalIgnoreCase)).Project;
    }
}
