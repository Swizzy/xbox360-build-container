namespace Xbox360Build.CommandLines;

public sealed class UnknownSettingException(string setting, string tool)
    : Exception($"The build rules for {tool} do not know the setting '{setting}'. It would change the build, so the build stops here.")
{
    public string Setting { get; } = setting;

    public string Tool { get; } = tool;
}
