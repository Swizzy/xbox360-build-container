namespace Xbox360Build.Wine;

/// <summary>Finds files by names that may differ in upper and lower case, as they may in Windows.</summary>
public static class LinuxFile
{
    /// <summary>Gives the path with the names that exist on disk. Parts that do not exist stay as they are.</summary>
    public static string Find(string path)
    {
        if (Path.Exists(path))
        {
            return path;
        }

        var parent = Path.GetDirectoryName(path);
        if (parent is null)
        {
            return path;
        }

        var folder = Find(parent);
        var name = Path.GetFileName(path);
        if (name.Length == 0)
        {
            // The path ends with a slash.
            return $"{folder}/";
        }

        var found = Path.Combine(folder, name);
        if (Path.Exists(found) || !Directory.Exists(folder))
        {
            return found;
        }

        return Directory.EnumerateFileSystemEntries(folder)
                        .Where(entry => string.Equals(Path.GetFileName(entry), name, StringComparison.OrdinalIgnoreCase))
                        .Order(StringComparer.Ordinal)
                        .FirstOrDefault(found);
    }

    /// <summary>
    /// Finds a file below a folder and gives its relative path as the disk spells it, or null. A mounted Windows
    /// folder opens a file under any spelling, so the names are taken from the folders' listings.
    /// </summary>
    /// <param name="path">Relative to the folder. A path that leads out of it is not found.</param>
    public static string? FindSpelling(string folder, string path)
    {
        var root = Path.GetFullPath(folder);
        var relative = Path.GetRelativePath(root, Path.GetFullPath(path, root));
        var current = root;

        foreach (var part in relative.Split('/'))
        {
            if (part == ".." || !Directory.Exists(current))
            {
                return null;
            }

            var names = Directory.EnumerateFileSystemEntries(current)
                                 .Select(entry => Path.GetFileName(entry))
                                 .Where(name => name.Equals(part, StringComparison.OrdinalIgnoreCase))
                                 .Order(StringComparer.Ordinal)
                                 .ToList();

            var found = names.Find(name => name == part) ?? names.FirstOrDefault();
            if (found is null)
            {
                return null;
            }

            current = Path.Combine(current, found);
        }

        if (!File.Exists(current))
        {
            return null;
        }

        return Path.GetRelativePath(root, current);
    }
}
