namespace Xbox360Build.Solutions;

/// <param name="Text">The solution to build.</param>
/// <param name="Configuration">The configuration's name as the solution spells it.</param>
/// <param name="Projects">The projects that must be built.</param>
/// <param name="LeftOut">Projects that cannot be built here.</param>
/// <param name="Disabled">Projects that the solution does not build in this configuration.</param>
public sealed record FilteredSolution(string Text,
                                      string Configuration,
                                      IReadOnlyList<SolutionProject> Projects,
                                      IReadOnlyList<LeftOutProject> LeftOut,
                                      IReadOnlyList<SolutionProject> Disabled);
