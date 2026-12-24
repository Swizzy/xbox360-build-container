using System.Xml.Linq;
using Xbox360Build.Wine;

namespace Xbox360Build.CommandLines;

/// <summary>
/// Turns project settings into command line options, using a tool's rule file (cl.xml, lib.xml, link.xml) from
/// the user's own XDK.
/// </summary>
public sealed class OptionRules
{
    /// <summary>Settings that never change what a tool produces and have no rule.</summary>
    private static readonly HashSet<string> NotOptions = new(StringComparer.OrdinalIgnoreCase)
    {
        // MSBuild's own metadata on every item.
        "FullPath",
        "RootDir",
        "Filename",
        "Extension",
        "RelativeDir",
        "Directory",
        "RecursiveDir",
        "Identity",
        "ModifiedTime",
        "CreatedTime",
        "AccessedTime",
        "DefiningProjectFullPath",
        "DefiningProjectDirectory",
        "DefiningProjectName",
        "DefiningProjectExtension",

        // Used by the build steps or the VS2010 user interface.
        "ExcludedFromBuild",
        "MinimalRebuildFromTracking",
        "FileType",
        "SubType",
        "DeploymentContent",

        // What the compiler does with its own crash reports. The XDK sets it but has no rule for it.
        "ErrorReporting",
    };

    private readonly string _tool;
    private readonly IReadOnlyList<OptionRule> _rules;
    private readonly Dictionary<string, OptionRule> _rulesByName;
    private readonly HashSet<string> _argumentNames;

    private OptionRules(string tool, IReadOnlyList<OptionRule> rules)
    {
        _tool = tool;
        _rules = rules;
        _rulesByName = rules.ToDictionary(rule => rule.Name, StringComparer.OrdinalIgnoreCase);
        _argumentNames = rules.SelectMany(rule => rule.Arguments.Concat(rule.Values.Values.SelectMany(value => value.Arguments)))
                              .Select(argument => argument.Property)
                              .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static OptionRules Load(string xmlPath)
    {
        var root = XDocument.Load(xmlPath).Root!;
        var tool = Attribute(root, "Name") ?? Path.GetFileNameWithoutExtension(xmlPath);
        var prefix = Attribute(root, "SwitchPrefix") ?? string.Empty;

        // Elements with a dot, such as Rule.Categories, describe the rule itself.
        var rules = root.Elements()
                        .Where(element => !element.Name.LocalName.Contains('.'))
                        .Select(element => ReadRule(element, prefix, xmlPath))
                        .ToList();

        return new OptionRules(tool, rules);
    }

    /// <summary>Gives the options in rule file order.</summary>
    /// <exception cref="UnknownSettingException">A setting or its value has no rule.</exception>
    public IReadOnlyList<string> Format(IReadOnlyDictionary<string, string> settings)
    {
        var values = settings.Where(setting => !string.IsNullOrWhiteSpace(setting.Value))
                             .ToDictionary(setting => setting.Key, setting => setting.Value.Trim(), StringComparer.OrdinalIgnoreCase);

        var unknown = values.Keys.FirstOrDefault(name => !_rulesByName.ContainsKey(name) && !NotOptions.Contains(name));
        if (unknown is not null)
        {
            throw new UnknownSettingException(unknown, _tool);
        }

        var options = new List<string>();
        foreach (var rule in _rules)
        {
            if (rule.InCommandLine && values.TryGetValue(rule.Name, out var value))
            {
                options.AddRange(FormatOne(rule, value, values));
            }
        }

        return options;
    }

    private static OptionRule ReadRule(XElement element, string defaultPrefix, string xmlPath)
    {
        var name = Attribute(element, "Name")
                ?? throw new InvalidDataException($"A rule without a name in {xmlPath}.");

        var kind = element.Name.LocalName switch
        {
            "BoolProperty"                    => OptionKind.Bool,
            "EnumProperty"                    => OptionKind.Enum,
            "StringProperty" or "IntProperty" => OptionKind.Text,
            "StringListProperty"              => OptionKind.List,
            _                                 => throw new InvalidDataException($"Unknown kind of rule {element.Name.LocalName} for {name} in {xmlPath}."),
        };

        var prefix = Attribute(element, "SwitchPrefix") ?? defaultPrefix;
        var values = new Dictionary<string, OptionValue>(StringComparer.OrdinalIgnoreCase);

        foreach (var value in element.Descendants().Where(child => child.Name.LocalName == "EnumValue"))
        {
            var valuePrefix = Attribute(value, "SwitchPrefix") ?? prefix;
            var valueSwitch = ReadSwitch(value, "Switch", valuePrefix);
            values.Add(Attribute(value, "Name")!, new OptionValue(valueSwitch, ReadArguments(value)));
        }

        IReadOnlyList<OptionArgument> arguments = [];
        if (kind != OptionKind.Enum)
        {
            arguments = ReadArguments(element);
        }

        var normalSwitch = ReadSwitch(element, "Switch", prefix);
        var reverseSwitch = ReadSwitch(element, "ReverseSwitch", prefix);
        var separator = Attribute(element, "Separator");
        var isPath = Attribute(element, "Subtype") is "file" or "folder";
        var inCommandLine = !string.Equals(Attribute(element, "IncludeInCommandLine"), "false", StringComparison.OrdinalIgnoreCase);

        return new OptionRule(name, kind, normalSwitch, reverseSwitch, separator, isPath, inCommandLine, values, arguments);
    }

    private static string ReadSwitch(XElement element, string attribute, string prefix)
    {
        var text = Attribute(element, attribute) ?? string.Empty;
        if (text.Length == 0)
        {
            return string.Empty;
        }

        return prefix + text;
    }

    private static List<OptionArgument> ReadArguments(XElement element)
    {
        return element.Descendants()
                      .Where(child => child.Name.LocalName == "Argument")
                      .Select(child => new OptionArgument(Attribute(child, "Property")!, Attribute(child, "Separator")))
                      .ToList();
    }

    private static string? Attribute(XElement element, string name) => element.Attribute(name)?.Value;

    private static string ConvertPath(OptionRule rule, string value)
    {
        // Relative paths stay as the project wrote them, as in VS2010.
        if (rule.IsPath && value.StartsWith('/'))
        {
            return WinePath.ToWindows(value);
        }

        return value;
    }

    private IEnumerable<string> FormatOne(OptionRule rule, string value, Dictionary<string, string> values)
    {
        switch (rule.Kind)
        {
            case OptionKind.Bool:
                return FormatBool(rule, value, values);
            case OptionKind.Enum:
                if (!rule.Values.TryGetValue(value, out var choice))
                {
                    throw new UnknownSettingException($"{rule.Name}={value}", _tool);
                }

                return WithArguments(choice.Switch, choice.Arguments, values);
            case OptionKind.List:
                return FormatList(rule, value);
            case OptionKind.Text:
                return FormatText(rule, value, values);
            default:
                throw new InvalidOperationException($"No formatting for {rule.Kind}.");
        }
    }

    private IEnumerable<string> FormatBool(OptionRule rule, string value, Dictionary<string, string> values)
    {
        if (!bool.TryParse(value, out var enabled))
        {
            throw new UnknownSettingException($"{rule.Name}={value}", _tool);
        }

        if (!enabled)
        {
            return WithArguments(rule.ReverseSwitch, [], values);
        }

        if (rule.Switch.Length == 0)
        {
            throw new UnknownSettingException(rule.Name, _tool);
        }

        return WithArguments(rule.Switch, rule.Arguments, values);
    }

    private IEnumerable<string> FormatText(OptionRule rule, string value, Dictionary<string, string> values)
    {
        if (rule.Switch.Length > 0)
        {
            var text = OptionText.Quote(ConvertPath(rule, OptionText.TrimQuotes(value)));
            return WithArguments(rule.Switch + rule.Separator + text, rule.Arguments, values);
        }

        if (rule.Name == "AdditionalOptions")
        {
            return [value];
        }

        if (_argumentNames.Contains(rule.Name))
        {
            // Written after the option it belongs to; without that option it has no effect.
            return [];
        }

        throw new UnknownSettingException(rule.Name, _tool);
    }

    private static IEnumerable<string> FormatList(OptionRule rule, string value)
    {
        var parts = value.Split(';')
                         .Select(OptionText.TrimQuotes)
                         .Where(part => part.Length > 0)
                         .Select(part => OptionText.QuoteIfNeeded(ConvertPath(rule, part)));

        if (rule.Separator is not null)
        {
            return [rule.Switch + string.Join(rule.Separator, parts)];
        }

        return parts.Select(part => rule.Switch + part);
    }

    private IEnumerable<string> WithArguments(string option, IReadOnlyList<OptionArgument> arguments, Dictionary<string, string> values)
    {
        if (option.Length == 0)
        {
            return [];
        }

        var text = option;
        foreach (var argument in arguments)
        {
            if (values.TryGetValue(argument.Property, out var value))
            {
                var rule = _rulesByName[argument.Property];
                var separator = argument.Separator ?? rule.Separator;
                var converted = ConvertPath(rule, OptionText.TrimQuotes(value));
                text += separator + OptionText.Quote(converted);
            }
        }

        return [text];
    }
}
