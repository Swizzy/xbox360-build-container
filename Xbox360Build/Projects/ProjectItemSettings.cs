namespace Xbox360Build.Projects;

/// <param name="Path">The path exactly as the project writes it.</param>
public sealed record ProjectItemSettings(string Path, IReadOnlyDictionary<string, string> Settings);
