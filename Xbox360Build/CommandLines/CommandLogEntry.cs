namespace Xbox360Build.CommandLines;

/// <param name="Inputs">The full paths of the inputs in upper case, separated by a vertical bar.</param>
/// <param name="Command">The options and inputs, without the tool's name.</param>
public sealed record CommandLogEntry(string Inputs, string Command);
