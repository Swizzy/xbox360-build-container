using Xbox360Build.CommandLines;
using Xbox360Build.Wine;

namespace Xbox360Build.Linking;

/// <summary>The command for the XDK's imagexex, which turns a linked program into a .xex file.</summary>
/// <param name="Arguments">Everything after the tool's name. The tool cannot read a response file.</param>
/// <param name="IgnoredOptions">
/// The project's AdditionalOptions. The XDK's own ImageXex target does not pass them to the tool, so using them
/// here would give another .xex than VS2010 does.
/// </param>
public sealed record ImageXexCommand(string Arguments, string IgnoredOptions)
{
    /// <exception cref="UnknownSettingException">A setting or its value has no rule.</exception>
    public static ImageXexCommand Create(IReadOnlyDictionary<string, string> settings, OptionRules rules)
    {
        var values = new Dictionary<string, string>(settings, StringComparer.OrdinalIgnoreCase);
        values.Remove("AdditionalOptions", out var ignoredOptions);
        values.Remove("InputFile", out var inputFile);

        if (string.IsNullOrWhiteSpace(inputFile))
        {
            throw new InvalidDataException("The project gives imagexex no input file.");
        }

        var words = rules.Format(values).Append(OptionText.Quote(WinePath.ToWindows(inputFile)));
        return new ImageXexCommand(string.Join(' ', words), (ignoredOptions ?? string.Empty).Trim());
    }
}
