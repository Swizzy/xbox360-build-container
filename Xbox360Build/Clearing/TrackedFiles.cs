using System.Diagnostics;
using System.Text;

namespace Xbox360Build.Clearing;

/// <summary>Asks git which files it tracks, in the project's repo and in every submodule or other repo inside it.</summary>
internal sealed class TrackedFiles(string root, bool isPartOfRepo)
{
    public const string GitName = ".git";

    // The files of each repo by its folder, or null when git cannot read the repo.
    private readonly Dictionary<string, HashSet<string>?> _filesByRepo = [];

    /// <summary>Gives the reason why git may need a file, or null.</summary>
    /// <param name="file">The full path of a file in the project folder.</param>
    public string? FindReason(string file)
    {
        var repo = FindRepo(file);
        if (repo is null)
        {
            if (isPartOfRepo)
            {
                return "may be tracked by the larger git repository around the project folder";
            }

            return null;
        }

        if (!_filesByRepo.TryGetValue(repo, out var files))
        {
            files = ListFiles(repo);
            _filesByRepo[repo] = files;
        }

        if (files is null)
        {
            return "is in a git repository that cannot be read here, so git cannot tell if it tracks the file";
        }

        if (files.Contains(Path.GetRelativePath(repo, file)))
        {
            return "is a file that git tracks";
        }

        return null;
    }

    private string? FindRepo(string file)
    {
        var folder = file;
        do
        {
            folder = Path.GetDirectoryName(folder)!;
            if (Path.Exists(Path.Combine(folder, GitName)))
            {
                return folder;
            }
        }
        while (folder.Length > root.Length);

        return null;
    }

    private static HashSet<string>? ListFiles(string repo)
    {
        var start = new ProcessStartInfo("git", ["ls-files", "-z"])
        {
            WorkingDirectory       = repo,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        };

        // Otherwise git answers for a repo further up when it cannot read this one.
        start.Environment["GIT_CEILING_DIRECTORIES"] = Path.GetDirectoryName(repo);
        using var git = Process.Start(start)!;
        var output = git.StandardOutput.ReadToEnd();
        git.WaitForExit();

        if (git.ExitCode != 0)
        {
            return null;
        }

        // Windows folders do not tell upper and lower case apart.
        return output.Split('\0', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}
