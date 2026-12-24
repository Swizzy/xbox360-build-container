namespace Xbox360Build.Building;

public static class ElapsedTime
{
    /// <summary>Gives minutes and seconds, also for more than an hour.</summary>
    public static string Format(TimeSpan time) => $"{(int)time.TotalMinutes:00}:{time.Seconds:00}";
}
