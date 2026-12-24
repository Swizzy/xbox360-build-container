using Xbox360Build.CommandLines;

namespace Xbox360Build.Compiling;

/// <summary>Decides which sources are compiled together, in which order and with which options.</summary>
public static class CompilePlan
{
    private const string PrecompiledHeader = "PrecompiledHeader";
    private const string CompileAs = "CompileAs";

    public static IReadOnlyList<CompileGroup> Create(IReadOnlyList<CompileSource> sources, OptionRules rules)
    {
        // Other sources read the precompiled header, so it has to exist first.
        var ordered = sources.Where(CreatesPrecompiledHeader)
                             .Concat(sources.Where(source => !CreatesPrecompiledHeader(source)));

        var withOptions = ordered.Select(source => (Options: rules.Format(EffectiveSettings(source)), source.Path));

        var groups = new List<CompileGroup>();
        foreach (var group in withOptions.GroupBy(source => string.Join('\n', source.Options)))
        {
            groups.Add(new CompileGroup(group.First().Options, group.Select(source => source.Path).ToList()));
        }

        return groups;
    }

    private static bool CreatesPrecompiledHeader(CompileSource source)
    {
        return Is(source.Setting(PrecompiledHeader), "Create");
    }

    /// <summary>Settles the settings that depend on each other, as the XDK's own targets do for VS2010.</summary>
    private static Dictionary<string, string> EffectiveSettings(CompileSource source)
    {
        var settings = new Dictionary<string, string>(source.Settings, StringComparer.OrdinalIgnoreCase);
        var precompiledHeader = source.Setting(PrecompiledHeader);
        if (precompiledHeader.Length == 0 || Is(precompiledHeader, "NotUsing"))
        {
            settings.Remove("PrecompiledHeaderFile");
            settings.Remove("PrecompiledHeaderOutputFile");
        }

        var listing = source.Setting("AssemblerOutput");
        if (listing.Length == 0 || Is(listing, "NoListing"))
        {
            settings.Remove("AssemblerListingLocation");
        }

        if (Is(source.Setting(CompileAs), "Default"))
        {
            if (Is(Path.GetExtension(source.Path), ".c"))
            {
                settings[CompileAs] = "CompileAsC";
            }
            else
            {
                settings[CompileAs] = "CompileAsCpp";
            }
        }

        if (Is(source.Setting("EnablePREfast"), "true"))
        {
            settings["PREfast"] = "Disabled";
        }

        return settings;
    }

    private static bool Is(string value, string expected)
    {
        return string.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
    }
}
