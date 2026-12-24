using Xbox360Build.CommandLines;
using static Xbox360Build.Tests.CommandLines.TestRules;

namespace Xbox360Build.Tests.CommandLines;

public sealed class OptionRulesTests : IDisposable
{
    // Written by hand in the XDK's rule format; the property order here is the expected option order.
    private const string RuleFile = """
        <Rule Name="TestTool" SwitchPrefix="/" xmlns="http://schemas.microsoft.com/build/2009/properties">
          <StringListProperty Name="AdditionalIncludeDirectories" Subtype="folder" Switch="I" />
          <EnumProperty Name="Optimization">
            <EnumValue Name="Disabled" Switch="Od" />
            <EnumValue Name="Full" Switch="Ox" />
            <EnumValue Name="Custom" Switch="" />
          </EnumProperty>
          <BoolProperty Name="IntrinsicFunctions" Switch="Oi" />
          <StringListProperty Name="PreprocessorDefinitions" Switch="D " />
          <BoolProperty Name="BufferSecurityCheck" Switch="GS" ReverseSwitch="GS-" />
          <EnumProperty Name="PrecompiledHeader">
            <EnumValue Name="Use" Switch="Yu">
              <Argument Property="PrecompiledHeaderFile" IsRequired="false" />
            </EnumValue>
            <EnumValue Name="NotUsing" Switch="" />
          </EnumProperty>
          <StringProperty Name="PrecompiledHeaderFile" Subtype="file" />
          <StringProperty Name="ObjectFileName" Subtype="file" Switch="Fo" />
          <StringProperty Name="OutputFile" Subtype="file" Switch="OUT" Separator=":" />
          <StringListProperty Name="DisabledFolders" Switch="skip " Separator=";" />
          <StringListProperty Name="AdditionalDependencies" Subtype="file" />
          <BoolProperty Name="GenerateMapFile" Switch="MAP">
            <Argument Property="MapFileName" IsRequired="false" />
          </BoolProperty>
          <StringProperty Name="MapFileName" Subtype="file" Separator=":" />
          <StringProperty Name="StackReserveSize" Switch="STACK" Separator=":">
            <Argument Property="StackCommitSize" IsRequired="false" Separator="," />
          </StringProperty>
          <StringProperty Name="StackCommitSize" />
          <StringProperty Name="LogFolder" IncludeInCommandLine="false" />
          <StringProperty Name="NoSwitch" />
          <StringProperty Name="AdditionalOptions" />
        </Rule>
        """;

    private static readonly OptionRules Rules = TestRules.Load(RuleFile);

    private readonly string _ruleFile = Path.GetTempFileName();

    [Theory]
    [InlineData("Optimization", "Full", "/Ox")]
    [InlineData("optimization", "full", "/Ox")]
    [InlineData("BufferSecurityCheck", "true", "/GS")]
    [InlineData("BufferSecurityCheck", "false", "/GS-")]
    [InlineData("ObjectFileName", @"Release\", """/Fo"Release\\" """)]
    [InlineData("ObjectFileName", @"Release\a.obj", """/Fo"Release\a.obj" """)]
    [InlineData("OutputFile", @"/src/json/Release\json.lib", """/OUT:"C:\src\json\Release\json.lib" """)]
    [InlineData("AdditionalDependencies", "d3d9.lib", "d3d9.lib")]
    [InlineData("DisabledFolders", "a;b", "/skip a;b")]
    [InlineData("AdditionalOptions", "  /MP -QVMX128  /FI\"a b.h\" ", "/MP -QVMX128  /FI\"a b.h\"")]
    public void Format_OneSetting_GivesOption(string setting, string value, string expected)
    {
        Rules.Format(Settings((setting, value))).ShouldBe([expected.TrimEnd()]);
    }

    [Theory]
    [InlineData("IntrinsicFunctions", "false")]
    [InlineData("Optimization", "Custom")]
    [InlineData("Optimization", "")]
    [InlineData("BufferSecurityCheck", " \r\n ")]
    [InlineData("LogFolder", "logs")]
    [InlineData("ExcludedFromBuild", "false")]
    [InlineData("FullPath", "/src/a.cpp")]
    [InlineData("NotInRules", "")]
    public void Format_SettingWithoutEffect_GivesNothing(string setting, string value)
    {
        Rules.Format(Settings((setting, value))).ShouldBeEmpty();
    }

    [Fact]
    public void Format_List_KeepsOrderAndSkipsEmptyParts()
    {
        Rules.Format(Settings(("PreprocessorDefinitions", "NDEBUG;; _XBOX;\r\n A=1;"))).ShouldBe(["/D NDEBUG", "/D _XBOX", "/D A=1"]);
    }

    [Fact]
    public void Format_List_QuotesOnlyWhatVisualStudioQuotes()
    {
        // Act
        var options = Rules.Format(Settings(("AdditionalIncludeDirectories", @".\;../../include;lib-a\include;""a b\"";/src/inc")));

        // Verify
        options.ShouldBe([@"/I.\", "/I../../include", @"/I""lib-a\include""", @"/I""a b\\""", @"/IC:\src\inc"]);
    }

    [Fact]
    public void Format_QuoteInDefinition_IsEscaped()
    {
        Rules.Format(Settings(("PreprocessorDefinitions", "NAME=\"x\""))).ShouldBe([@"/D ""NAME=\""x\"""""]);
    }

    [Fact]
    public void Format_SeveralSettings_UsesRuleFileOrder()
    {
        // Setup
        var settings = Settings(("AdditionalOptions", "/MP"),
                                ("BufferSecurityCheck", "false"),
                                ("IntrinsicFunctions", "true"),
                                ("Optimization", "Full"));

        // Act
        var options = Rules.Format(settings);

        // Verify
        options.ShouldBe(["/Ox", "/Oi", "/GS-", "/MP"]);
    }

    [Fact]
    public void Format_Arguments_FollowTheirOption()
    {
        Rules.Format(Settings(("PrecompiledHeader", "Use"), ("PrecompiledHeaderFile", "stdafx.h"))).ShouldBe(["/Yu\"stdafx.h\""]);
        Rules.Format(Settings(("PrecompiledHeader", "Use"))).ShouldBe(["/Yu"]);
        Rules.Format(Settings(("PrecompiledHeader", "NotUsing"), ("PrecompiledHeaderFile", "stdafx.h"))).ShouldBeEmpty();
        Rules.Format(Settings(("GenerateMapFile", "true"), ("MapFileName", "a.map"))).ShouldBe(["/MAP:\"a.map\""]);
        Rules.Format(Settings(("StackReserveSize", "100"), ("StackCommitSize", "50"))).ShouldBe(["/STACK:\"100\",\"50\""]);
    }

    [Theory]
    [InlineData("OmitFramePointers", "true", "OmitFramePointers")]
    [InlineData("NoSwitch", "x", "NoSwitch")]
    [InlineData("Optimization", "Fastest", "Optimization=Fastest")]
    [InlineData("IntrinsicFunctions", "yes", "IntrinsicFunctions=yes")]
    public void Format_UnknownSetting_Throws(string setting, string value, string named)
    {
        // Act
        var error = Should.Throw<UnknownSettingException>(() => Rules.Format(Settings((setting, value))));

        // Verify
        error.Message.ShouldBe($"The build rules for TestTool do not know the setting '{named}'. It would change the build, so the build stops here.");
    }

    [Fact]
    public void Load_UnknownKindOfRule_Throws()
    {
        // Setup
        File.WriteAllText(_ruleFile, """<Rule Name="T"><OddProperty Name="A" Switch="a" /></Rule>""");

        // Act
        var error = Should.Throw<InvalidDataException>(() => OptionRules.Load(_ruleFile));

        // Verify
        error.Message.ShouldBe($"Unknown kind of rule OddProperty for A in {_ruleFile}.");
    }

    public void Dispose()
    {
        // Cleanup
        File.Delete(_ruleFile);
    }
}
