namespace Xbox360Build.Compiling;

/// <summary>Sources that share one compiler call.</summary>
public sealed record CompileGroup(IReadOnlyList<string> Options, IReadOnlyList<string> Sources);
