namespace Xbox360Build.Solutions;

/// <param name="Path">The project file as it is spelled on disk, or as the solution names it when there is no such file.</param>
/// <param name="Configuration">What the solution chooses for the project, such as "Release|Xbox 360", or null.</param>
public sealed record SolutionProject(string Name, string Path, string? Configuration);
