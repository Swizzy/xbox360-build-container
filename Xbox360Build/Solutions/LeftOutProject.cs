namespace Xbox360Build.Solutions;

/// <param name="Reason">The end of a sentence that starts with the project's name.</param>
/// <param name="WasWanted">False for a project that this configuration does not build anyway.</param>
public sealed record LeftOutProject(SolutionProject Project, string Reason, bool WasWanted);
