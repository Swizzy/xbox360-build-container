namespace Xbox360Build.Logging;

public enum ProjectOutcome
{
    Built,
    Failed,

    /// <summary>Not started, because a project it needs failed.</summary>
    Blocked,
}
