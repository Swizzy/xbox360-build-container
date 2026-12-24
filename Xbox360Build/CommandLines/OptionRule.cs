namespace Xbox360Build.CommandLines;

/// <summary>How one setting becomes a command line option. Switches include their prefix, such as "/GS-".</summary>
public sealed record OptionRule(string Name,
                                OptionKind Kind,
                                string Switch,
                                string ReverseSwitch,
                                string? Separator,
                                bool IsPath,
                                bool InCommandLine,
                                IReadOnlyDictionary<string, OptionValue> Values,
                                IReadOnlyList<OptionArgument> Arguments);
