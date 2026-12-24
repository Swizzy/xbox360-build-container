using Xbox360Build.CommandLines;

namespace Xbox360Build.Linking;

/// <summary>Builds the linker's command from project settings, the way VS2010 and the XDK's link step do.</summary>
public static class LinkCommand
{
    private const string Tool = "Link";

    private static readonly (string Setting, string Value)[] FixedSettings =
    [
        ("Machine", "PPCBE"),
        ("RandomizedBaseAddress", "false"),
        ("DataExecutionPrevention", "false"),
    ];

    /// <summary>Gives the command as words: options and system libraries, then the inputs, then the project's own options.</summary>
    /// <param name="inputs">Object files and referenced libraries, with Windows paths, in link order.</param>
    /// <exception cref="UnknownSettingException">A setting or its value has no rule.</exception>
    public static IReadOnlyList<string> Create(IReadOnlyDictionary<string, string> settings,
                                               IEnumerable<string> inputs,
                                               OptionRules rules)
    {
        var values = settings.Where(setting => !string.IsNullOrWhiteSpace(setting.Value))
                             .ToDictionary(setting => setting.Key, setting => setting.Value.Trim(), StringComparer.OrdinalIgnoreCase);

        var ownOptions = new List<string>();
        CheckFixedSettings(values);
        AddUserAccountControl(values, ownOptions);

        var typeLibraryResource = Take(values, "TypeLibraryResourceID");
        if (typeLibraryResource.Length > 0)
        {
            ownOptions.Add($"/TLBID:{typeLibraryResource}");
        }

        ApplyXdkLinkStep(values);
        var additionalOptions = Take(values, "AdditionalOptions");
        List<string> command = [.. rules.Format(values), .. ownOptions, .. inputs.Select(OptionText.QuoteIfNeeded)];

        if (additionalOptions.Length > 0)
        {
            command.Add(additionalOptions);
        }

        return command;
    }

    /// <summary>
    /// The XDK sets these to fixed values, and its own Link task writes no option for them. Another value would
    /// ask for something the console does not have.
    /// </summary>
    private static void CheckFixedSettings(Dictionary<string, string> values)
    {
        foreach (var (setting, fixedValue) in FixedSettings)
        {
            var value = Take(values, setting);
            if (value.Length > 0 && !value.Equals(fixedValue, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnknownSettingException($"{setting}={value}", Tool);
            }
        }
    }

    /// <summary>VS2010 writes these options itself; the XDK's rule file does not have them.</summary>
    private static void AddUserAccountControl(Dictionary<string, string> values, List<string> options)
    {
        var enabled = Take(values, "EnableUAC");
        var level = Take(values, "UACExecutionLevel");
        var access = Take(values, "UACUIAccess");

        if (enabled.Length == 0)
        {
            return;
        }

        if (!ReadBool("EnableUAC", enabled))
        {
            options.Add("/MANIFESTUAC:NO");
            return;
        }

        var levelName = level.ToUpperInvariant() switch
        {
            "" or "ASINVOKER"      => "asInvoker",
            "HIGHESTAVAILABLE"     => "highestAvailable",
            "REQUIREADMINISTRATOR" => "requireAdministrator",
            _                      => throw new UnknownSettingException($"UACExecutionLevel={level}", Tool),
        };

        var accessName = "false";
        if (access.Length > 0 && ReadBool("UACUIAccess", access))
        {
            accessName = "true";
        }

        options.Add($"/MANIFESTUAC:\"level='{levelName}' uiAccess='{accessName}'\"");
    }

    /// <summary>Repeats the changes that the XDK's own Link target makes to the settings before it links.</summary>
    private static void ApplyXdkLinkStep(Dictionary<string, string> values)
    {
        if (values.TryGetValue("StackCommitSize", out var stackSize))
        {
            values["StackReserveSize"] = stackSize;
        }

        var mode = values.GetValueOrDefault("LinkTimeCodeGeneration", string.Empty);
        var usesProfile = mode.Equals("PGInstrument", StringComparison.OrdinalIgnoreCase)
                       || mode.Equals("PGOptimization", StringComparison.OrdinalIgnoreCase);

        if (!usesProfile)
        {
            values.Remove("ProfileGuidedDatabase");
        }
    }

    private static bool ReadBool(string setting, string value)
    {
        if (!bool.TryParse(value, out var result))
        {
            throw new UnknownSettingException($"{setting}={value}", Tool);
        }

        return result;
    }

    private static string Take(Dictionary<string, string> values, string name)
    {
        values.Remove(name, out var value);
        return value ?? string.Empty;
    }
}
