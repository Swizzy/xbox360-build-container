namespace Xbox360Build.Clearing;

/// <param name="Path">Relative to the project folder.</param>
/// <param name="Reason">Why the file was not deleted: the end of a sentence that starts with its path.</param>
public sealed record KeptFile(string Path, string Reason);
