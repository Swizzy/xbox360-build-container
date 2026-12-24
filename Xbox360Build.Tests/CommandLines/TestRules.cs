using Xbox360Build.CommandLines;

namespace Xbox360Build.Tests.CommandLines;

/// <summary>Prepares rules and settings for the tests.</summary>
internal static class TestRules
{
    public static OptionRules Load(string xml)
    {
        var path = Path.GetTempFileName();
        File.WriteAllText(path, xml);

        try
        {
            return OptionRules.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    public static Dictionary<string, string> Settings(params (string Name, string Value)[] settings)
    {
        return settings.ToDictionary(setting => setting.Name, setting => setting.Value);
    }
}
