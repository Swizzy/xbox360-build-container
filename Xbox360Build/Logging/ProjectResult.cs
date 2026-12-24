namespace Xbox360Build.Logging;

/// <param name="Took">How long the project's own work took, or null if it did not start.</param>
public sealed record ProjectResult(ProjectOutcome Outcome, TimeSpan? Took);
