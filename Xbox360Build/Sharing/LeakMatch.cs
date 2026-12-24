namespace Xbox360Build.Sharing;

/// <summary>A file with the same content as an XDK file.</summary>
/// <param name="InHistory">Whether the file is in a commit, or in the folder as it is now.</param>
public sealed record LeakMatch(string File, bool InHistory);
