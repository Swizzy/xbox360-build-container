using Spectre.Console;
using Xbox360Build.Terminal;

namespace Xbox360Build.Sharing;

/// <summary>Looks for XDK files where they must not be.</summary>
public static class LeakCheck
{
    /// <summary>Checks the files in a git repo, including all of its history.</summary>
    /// <exception cref="InvalidDataException">There are no checksums to compare with, or git cannot read all of the repo.</exception>
    public static LeakCheckResult CheckRepo(string checksumFile, string repoFolder)
    {
        var checksums = XdkChecksums.Read(checksumFile);
        var repo = GitRepo.Open(repoFolder);

        Screen.Output.WriteLine("Step 1/2: checking the files in the repo folder", Styles.Step);
        var files = FolderFiles.Hash(repo.ListFiles().Select(repo.FullPath), repo.FullPath(string.Empty));

        Screen.Output.WriteLine("Step 2/2: checking the files in all commits", Styles.Step);
        var historyFiles = repo.ReadHistory().ToList();

        var matches = FindMatches(files, checksums, isHistory: false).Concat(FindMatches(historyFiles, checksums, isHistory: true));
        return new LeakCheckResult(checksums.Count, files.Count, historyFiles.Count, matches.ToList());
    }

    /// <summary>Checks all files in a folder, which can be the top folder of the container.</summary>
    /// <exception cref="InvalidDataException">There are no checksums to compare with.</exception>
    public static LeakCheckResult CheckFolder(string checksumFile, string folder)
    {
        var checksums = XdkChecksums.Read(checksumFile);

        Screen.Output.WriteLine($"Checking the files in {folder}", Styles.Step);
        var files = FolderFiles.Hash(FolderFiles.List(folder), folder);

        return new LeakCheckResult(checksums.Count, files.Count, HistoryFiles: 0, FindMatches(files, checksums, isHistory: false).ToList());
    }

    private static IEnumerable<LeakMatch> FindMatches(IEnumerable<(string Name, ContentHashes Hashes)> files, XdkChecksums checksums, bool isHistory)
    {
        return files.Where(file => checksums.Contains(file.Hashes))
                    .Select(file => new LeakMatch(file.Name, isHistory));
    }
}
