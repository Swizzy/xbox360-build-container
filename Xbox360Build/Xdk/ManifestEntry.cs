namespace Xbox360Build.Xdk;

/// <summary>One row of the XDK installer's manifest.csv.</summary>
public sealed record ManifestEntry(string Language, string Operation, string Root, string Source, string? Destination);
