using System.IO.Enumeration;

namespace Xbox360Build.Sharing;

/// <summary>Finds and reads the files in a folder.</summary>
internal static class FolderFiles
{
    // Linux makes up what is in these folders. Reading some of those files never ends.
    private static readonly string[] SystemFolders = ["/dev", "/proc", "/sys"];

    /// <summary>Gives all files below the folder that are not empty, without links and Linux's own system folders.</summary>
    public static IEnumerable<string> List(string folder)
    {
        var options = new EnumerationOptions
        {
            AttributesToSkip      = FileAttributes.ReparsePoint,
            IgnoreInaccessible    = false,
            RecurseSubdirectories = true,
        };

        return new FileSystemEnumerable<string>(folder, (ref FileSystemEntry entry) => entry.ToFullPath(), options)
        {
            // Pipes count as empty too. Opening one would wait forever, and .NET makes one for each running program.
            ShouldIncludePredicate = (ref FileSystemEntry entry) => !entry.IsDirectory && entry.Length > 0,
            ShouldRecursePredicate = (ref FileSystemEntry entry) => !SystemFolders.Contains(entry.ToFullPath()),
        };
    }

    /// <summary>Reads the files and names them relative to the folder. Empty files are left out.</summary>
    public static IReadOnlyList<(string Name, ContentHashes Hashes)> Hash(IEnumerable<string> files, string folder)
    {
        return files.AsParallel()
                    .AsOrdered()
                    .Select(file => (Name: Path.GetRelativePath(folder, file), Hashes: ContentHashes.OfFile(file)))
                    .Where(file => file.Hashes is not null)
                    .Select(file => (file.Name, file.Hashes!))
                    .ToList();
    }
}
