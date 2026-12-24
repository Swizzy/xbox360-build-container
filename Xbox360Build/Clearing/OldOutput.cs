using Xbox360Build.Wine;

namespace Xbox360Build.Clearing;

/// <summary>
/// Deletes what earlier builds left in the user's folder. The build works on people's own files, so everything
/// that could be more than an old result is kept.
/// </summary>
public static class OldOutput
{
    /// <param name="root">The project folder.</param>
    /// <param name="outputs">Full paths of the files that the projects of this build make. Nothing else is deleted.</param>
    /// <param name="findUser">Gives the name of a project that reads a file as source or input, or null.</param>
    /// <param name="isPartOfRepo">The project folder is below the top folder of a git repo, which cannot be asked here.</param>
    /// <returns>The outputs that exist and were not deleted.</returns>
    public static IReadOnlyList<KeptFile> Delete(string root,
                                                 IEnumerable<string> outputs,
                                                 Func<string, string?> findUser,
                                                 bool isPartOfRepo,
                                                 Action<string> reportDeleted)
    {
        var tracked = new TrackedFiles(root, isPartOfRepo);
        var kept = new List<KeptFile>();
        foreach (var file in FindExisting(outputs))
        {
            var path = Path.GetRelativePath(root, file);
            var reason = FindPlaceProblem(root, path) ?? FindUseProblem(file, findUser) ?? tracked.FindReason(file) ?? FindWriteProblem(file);
            if (reason is null)
            {
                File.Delete(file);
                reportDeleted(path);
            }
            else
            {
                kept.Add(new KeptFile(path, reason));
            }
        }

        return kept;
    }

    /// <summary>Gives the outputs that exist, spelled as on disk. In a new clone whole folders are missing, so those are looked up once.</summary>
    private static IEnumerable<string> FindExisting(IEnumerable<string> outputs)
    {
        return outputs.GroupBy(file => Path.GetDirectoryName(file)!)
                      .Select(files => (Folder: LinuxFile.Find(files.Key), Names: files.Select(file => Path.GetFileName(file))))
                      .Where(files => Directory.Exists(files.Folder))
                      .SelectMany(files => files.Names.Select(name => LinuxFile.Find(Path.Combine(files.Folder, name))))
                      .Distinct(StringComparer.Ordinal)
                      .Where(Path.Exists);
    }

    private static string? FindPlaceProblem(string root, string path)
    {
        var parts = path.Split('/');
        if (parts[0] == ".." || Path.IsPathRooted(path))
        {
            return "is outside the project folder";
        }

        if (parts.Contains(TrackedFiles.GitName, StringComparer.OrdinalIgnoreCase))
        {
            return "belongs to git's own data";
        }

        var current = root;
        foreach (var part in parts)
        {
            current = Path.Combine(current, part);
            if (new FileInfo(current).LinkTarget is not null)
            {
                return $"is reached through the link {Path.GetRelativePath(root, current)}";
            }
        }

        if (Directory.Exists(current))
        {
            return "is a folder";
        }

        return null;
    }

    private static string? FindUseProblem(string file, Func<string, string?> findUser)
    {
        var user = findUser(file);
        if (user is null)
        {
            return null;
        }

        return $"is a source or input of the project {user}";
    }

    /// <summary>Opens the file for writing and changes nothing. Read-only files can be deleted, but somebody protected them.</summary>
    private static string? FindWriteProblem(string file)
    {
        const string Problem = "is read-only or open in another program";
        if (!File.GetUnixFileMode(file).HasFlag(UnixFileMode.UserWrite))
        {
            return Problem;
        }

        try
        {
            using var opened = new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            return null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return $"{Problem} ({error.Message})";
        }
    }
}
