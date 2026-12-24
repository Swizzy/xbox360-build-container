namespace Xbox360Build.Sharing;

/// <summary>What the leak check compared and found. Empty files do not count.</summary>
/// <param name="HistoryFiles">The number of different file contents in all commits of a repo.</param>
public sealed record LeakCheckResult(int Checksums, int Files, int HistoryFiles, IReadOnlyList<LeakMatch> Matches);
