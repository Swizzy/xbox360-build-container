using Xbox360Build.Projects;
using Xbox360Build.Wine;

namespace Xbox360Build.Compiling;

/// <param name="Path">The path as the project gives it.</param>
public sealed record CompileSource(string Path, IReadOnlyDictionary<string, string> Settings)
{
    /// <summary>The object file as VS2010 names it, relative to the project folder unless the project says otherwise.</summary>
    public string ObjectFile
    {
        get
        {
            var setting = WinePath.ToWindows(Setting("ObjectFileName"));
            if (setting.Length == 0 || setting.EndsWith('\\'))
            {
                return $"{setting}{System.IO.Path.GetFileNameWithoutExtension(WinePath.ToLinux(Path))}.obj";
            }

            return setting;
        }
    }

    public string Setting(string name) => Settings.GetValueOrDefault(name, string.Empty).Trim();

    /// <summary>Gives the sources a project compiles, in its order.</summary>
    public static IEnumerable<CompileSource> All(ProjectSettings project)
    {
        return project.Items("ClCompile")
                      .Select(item => new CompileSource(CommandPath(item.Path), item.Settings))
                      .Where(source => !source.Setting("ExcludedFromBuild").Equals("true", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Keeps a relative path as written: the compiler puts it into the output through __FILE__.</summary>
    private static string CommandPath(string path)
    {
        if (path.StartsWith('/'))
        {
            return WinePath.ToWindows(path);
        }

        return path;
    }
}
