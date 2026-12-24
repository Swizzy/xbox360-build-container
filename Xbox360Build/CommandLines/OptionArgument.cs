namespace Xbox360Build.CommandLines;

/// <summary>Another setting whose value is written directly after an option, such as the header after /Yu.</summary>
/// <param name="Separator">Text before the value, or null to use the separator of the other setting.</param>
public sealed record OptionArgument(string Property, string? Separator);
