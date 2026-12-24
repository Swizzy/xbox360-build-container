namespace Xbox360Build.CommandLines;

/// <summary>One allowed value of an enum setting. An empty switch means the value adds no option.</summary>
public sealed record OptionValue(string Switch, IReadOnlyList<OptionArgument> Arguments);
