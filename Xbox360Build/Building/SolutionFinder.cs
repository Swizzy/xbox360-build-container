using Xbox360Build.Wine;

namespace Xbox360Build.Building;

/// <summary>Finds the solution to build in the project folder.</summary>
public static class SolutionFinder
{
    private const string Extension = ".sln";

    /// <param name="name">The solution the user asked for, or null when there should be only one.</param>
    /// <returns>The solution's path, relative to the folder.</returns>
    /// <exception cref="InvalidDataException">There is no such solution, or there are several.</exception>
    public static string Find(string folder, string? name)
    {
        if (name is not null)
        {
            return FindNamed(folder, name);
        }

        var solutions = Directory.EnumerateFiles(folder)
                                 .Where(file => Path.GetExtension(file).Equals(Extension, StringComparison.OrdinalIgnoreCase))
                                 .Select(file => Path.GetFileName(file))
                                 .Order(StringComparer.Ordinal)
                                 .ToList();

        switch (solutions)
        {
            case [string only]:
                return only;
            case []:
                throw new InvalidDataException("The project folder has no .sln file. Give the folder that contains the whole project. "
                                             + "If the .sln file is in a folder below it, add --solution <folder/name.sln>.");
            default:
                var names = string.Join(", ", solutions);
                throw new InvalidDataException($"The project folder has several .sln files: {names}. Choose one with --solution <name.sln>.");
        }
    }

    private static string FindNamed(string folder, string name)
    {
        var file = LinuxFile.FindSpelling(folder, name);
        if (file is null || !Path.GetExtension(file).Equals(Extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDataException($"There is no solution '{name}' in the project folder. Give its path relative to that folder.");
        }

        return file;
    }
}
