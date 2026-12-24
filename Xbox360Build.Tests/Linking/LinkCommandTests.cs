using Xbox360Build.CommandLines;
using Xbox360Build.Linking;
using Xbox360Build.Tests.CommandLines;
using static Xbox360Build.Tests.CommandLines.TestRules;

namespace Xbox360Build.Tests.Linking;

public sealed class LinkCommandTests
{
    // Written by hand in the XDK's rule format, with only the settings these tests use.
    private const string RuleFile = """
        <Rule Name="Link" SwitchPrefix="/" xmlns="http://schemas.microsoft.com/build/2009/properties">
          <StringProperty Name="OutputFile" Subtype="file" Switch="OUT" Separator=":" />
          <StringListProperty Name="AdditionalDependencies" Subtype="file" />
          <StringProperty Name="StackReserveSize" Switch="STACK" Separator=":">
            <Argument Property="StackCommitSize" IsRequired="false" Separator="," />
          </StringProperty>
          <StringProperty Name="StackCommitSize" />
          <StringProperty Name="ProfileGuidedDatabase" Subtype="file" Switch="PGD" Separator=":" />
          <EnumProperty Name="LinkTimeCodeGeneration">
            <EnumValue Name="UseLinkTimeCodeGeneration" Switch="LTCG" />
            <EnumValue Name="PGInstrument" Switch="LTCG:PGInstrument" />
            <EnumValue Name="PGOptimization" Switch="LTCG:PGOptimize" />
          </EnumProperty>
          <StringProperty Name="AdditionalOptions" />
        </Rule>
        """;

    private static readonly OptionRules Rules = TestRules.Load(RuleFile);

    [Fact]
    public void Create_PutsLibrariesBeforeInputsAndAdditionalOptionsLast()
    {
        // Setup
        string[] inputs = [@"Release\b.obj", @"Release\a.obj", @"C:\src\my-lib\x.lib"];
        var settings = Settings(("AdditionalOptions", "/dll /XEX:NO"),
                                ("AdditionalDependencies", "d3d9.lib;xnet.lib"));

        // Act
        var command = LinkCommand.Create(settings, inputs, Rules);

        // Verify
        command.ShouldBe(["d3d9.lib", "xnet.lib", @"Release\b.obj", @"Release\a.obj", "\"C:\\src\\my-lib\\x.lib\"", "/dll /XEX:NO"]);
    }

    [Fact]
    public void Create_StackCommitSize_IsAlsoTheReserveSize()
    {
        LinkCommand.Create(Settings(("StackCommitSize", "262144"), ("StackReserveSize", "1")), inputs: [], Rules).ShouldBe(["/STACK:\"262144\",\"262144\""]);
    }

    [Theory]
    [InlineData("UseLinkTimeCodeGeneration", "/LTCG")]
    [InlineData("PGInstrument", "/PGD:\"a.pgd\" /LTCG:PGInstrument")]
    [InlineData("PGOptimization", "/PGD:\"a.pgd\" /LTCG:PGOptimize")]
    public void Create_ProfileDatabase_OnlyWithProfiling(string mode, string expected)
    {
        string.Join(' ', LinkCommand.Create(Settings(("LinkTimeCodeGeneration", mode), ("ProfileGuidedDatabase", "a.pgd")), inputs: [], Rules)).ShouldBe(expected);
    }

    [Theory]
    [InlineData("AsInvoker", "false", "/MANIFESTUAC:\"level='asInvoker' uiAccess='false'\"")]
    [InlineData("HighestAvailable", "false", "/MANIFESTUAC:\"level='highestAvailable' uiAccess='false'\"")]
    [InlineData("RequireAdministrator", "true", "/MANIFESTUAC:\"level='requireAdministrator' uiAccess='true'\"")]
    public void Create_UserAccountControl_GivesManifestOption(string level, string access, string expected)
    {
        LinkCommand.Create(Settings(("EnableUAC", "true"), ("UACExecutionLevel", level), ("UACUIAccess", access)), inputs: [], Rules).ShouldBe([expected]);
    }

    [Fact]
    public void Create_UserAccountControlOff_GivesNo()
    {
        LinkCommand.Create(Settings(("EnableUAC", "false"), ("UACExecutionLevel", "AsInvoker")), inputs: [], Rules).ShouldBe(["/MANIFESTUAC:NO"]);
    }

    [Fact]
    public void Create_UnknownExecutionLevel_Throws()
    {
        // Act
        var error = Should.Throw<UnknownSettingException>(() => LinkCommand.Create(Settings(("EnableUAC", "true"), ("UACExecutionLevel", "Other")), inputs: [], Rules));

        // Verify
        error.Message.ShouldBe("The build rules for Link do not know the setting 'UACExecutionLevel=Other'. It would change the build, so the build stops here.");
    }

    [Fact]
    public void Create_TypeLibraryResource_GivesOption()
    {
        LinkCommand.Create(Settings(("TypeLibraryResourceID", "1")), inputs: [], Rules).ShouldBe(["/TLBID:1"]);
    }

    [Theory]
    [InlineData("Machine", "PPCBE")]
    [InlineData("Machine", "")]
    [InlineData("RandomizedBaseAddress", "false")]
    [InlineData("DataExecutionPrevention", "false")]
    public void Create_SettingTheXdkFixes_GivesNoOption(string setting, string value)
    {
        LinkCommand.Create(Settings((setting, value)), inputs: [], Rules).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Machine", "X86", "Machine=X86")]
    [InlineData("RandomizedBaseAddress", "true", "RandomizedBaseAddress=true")]
    [InlineData("SomethingNew", "1", "SomethingNew")]
    public void Create_SettingWithoutRule_Throws(string setting, string value, string named)
    {
        // Act
        var error = Should.Throw<UnknownSettingException>(() => LinkCommand.Create(Settings((setting, value)), inputs: [], Rules));

        // Verify
        error.Message.ShouldBe($"The build rules for Link do not know the setting '{named}'. It would change the build, so the build stops here.");
    }
}
