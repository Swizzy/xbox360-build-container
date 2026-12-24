using Xbox360Build.CommandLines;
using Xbox360Build.Linking;
using Xbox360Build.Tests.CommandLines;
using static Xbox360Build.Tests.CommandLines.TestRules;

namespace Xbox360Build.Tests.Linking;

public sealed class ImageXexCommandTests
{
    // Written by hand in the XDK's rule format, with only the settings these tests use.
    private const string RuleFile = """
        <Rule Name="ImageXex" SwitchPrefix="/" xmlns="http://schemas.microsoft.com/build/2009/properties">
          <StringProperty Name="ConfigurationFile" Subtype="file" Switch="config:" />
          <StringProperty Name="ImageXexOutput" Subtype="file" Switch="out:" />
          <StringProperty Name="BaseAddress" Switch="baseaddr:" />
          <BoolProperty Name="MultiDiscTitle" Switch="privilege:15 /privilege:16" />
          <StringProperty Name="AdditionalOptions" />
        </Rule>
        """;

    private static readonly OptionRules Rules = TestRules.Load(RuleFile);

    [Fact]
    public void Create_PutsTheProgramLast()
    {
        // Setup
        var settings = Settings(("InputFile", "/src/a/Release/a.dll"),
                                ("ImageXexOutput", @"/src/a/Release\a.xex"),
                                ("BaseAddress", "0x85000000"),
                                ("ConfigurationFile", "xex.xml"),
                                ("MultiDiscTitle", "true"));

        // Act
        var command = ImageXexCommand.Create(settings, Rules);

        // Verify
        var expected = """/config:"xex.xml" /out:"C:\src\a\Release\a.xex" /baseaddr:"0x85000000" /privilege:15 /privilege:16 "C:\src\a\Release\a.dll" """.TrimEnd();

        command.Arguments.ShouldBe(expected);
        command.IgnoredOptions.ShouldBeEmpty();
    }

    [Fact]
    public void Create_AdditionalOptions_AreReportedAndNotUsed()
    {
        // Act
        var command = ImageXexCommand.Create(Settings(("InputFile", "a.exe"), ("AdditionalOptions", "/format:raw ")), Rules);

        // Verify
        command.Arguments.ShouldBe("\"a.exe\"");
        command.IgnoredOptions.ShouldBe("/format:raw");
    }

    [Fact]
    public void Create_SettingWithoutRule_Throws()
    {
        // Act
        var error = Should.Throw<UnknownSettingException>(() => ImageXexCommand.Create(Settings(("InputFile", "a.exe"), ("SomethingNew", "1")), Rules));

        // Verify
        error.Message.ShouldBe("The build rules for ImageXex do not know the setting 'SomethingNew'. It would change the build, so the build stops here.");
    }
}
