using Xbox360Build.CommandLines;
using Xbox360Build.Compiling;
using Xbox360Build.Tests.CommandLines;

namespace Xbox360Build.Tests.Compiling;

public sealed class CompilePlanTests
{
    private const string RuleFile = """
        <Rule Name="TestCompiler" SwitchPrefix="/">
          <EnumProperty Name="WarningLevel">
            <EnumValue Name="Level3" Switch="W3" />
            <EnumValue Name="Level4" Switch="W4" />
          </EnumProperty>
          <EnumProperty Name="PrecompiledHeader">
            <EnumValue Name="Create" Switch="Yc"><Argument Property="PrecompiledHeaderFile" /></EnumValue>
            <EnumValue Name="Use" Switch="Yu"><Argument Property="PrecompiledHeaderFile" /></EnumValue>
            <EnumValue Name="NotUsing" Switch="" />
          </EnumProperty>
          <StringProperty Name="PrecompiledHeaderFile" />
          <StringProperty Name="PrecompiledHeaderOutputFile" Switch="Fp" />
          <EnumProperty Name="AssemblerOutput">
            <EnumValue Name="NoListing" Switch="" />
            <EnumValue Name="All" Switch="FAcs" />
          </EnumProperty>
          <StringProperty Name="AssemblerListingLocation" Switch="Fa" />
          <StringProperty Name="ObjectFileName" Switch="Fo" />
          <EnumProperty Name="CompileAs">
            <EnumValue Name="Default" Switch="" />
            <EnumValue Name="CompileAsC" Switch="TC" />
            <EnumValue Name="CompileAsCpp" Switch="TP" />
          </EnumProperty>
        </Rule>
        """;

    private static readonly OptionRules Rules = TestRules.Load(RuleFile);

    [Fact]
    public void Create_EqualOptions_ShareOneCallInProjectOrder()
    {
        // Setup
        CompileSource[] sources =
        [
            Source("a.cpp", ("WarningLevel", "Level3")),
            Source("b.cpp", ("WarningLevel", "Level4")),
            Source("c.cpp", ("WarningLevel", "Level3")),
        ];

        // Act
        var groups = CompilePlan.Create(sources, Rules);

        // Verify
        groups[0].Sources.ShouldBe(["a.cpp", "c.cpp"]);
        groups[1].Sources.ShouldBe(["b.cpp"]);
        groups[0].Options.ShouldBe(["/W3"]);
    }

    [Fact]
    public void Create_PrecompiledHeader_ComesFirst()
    {
        // Setup
        (string, string)[] use =
        [
            ("PrecompiledHeader", "Use"),
            ("PrecompiledHeaderFile", "x.h"),
            ("PrecompiledHeaderOutputFile", "x.pch"),
        ];

        (string, string)[] create =
        [
            ("PrecompiledHeader", "Create"),
            ("PrecompiledHeaderFile", "x.h"),
            ("PrecompiledHeaderOutputFile", "x.pch"),
        ];

        // Act
        var groups = CompilePlan.Create([Source("a.cpp", use), Source("x.cpp", create), Source("b.cpp", use)], Rules);

        // Verify
        groups[0].Sources.ShouldBe(["x.cpp"]);
        groups[0].Options.ShouldBe(["/Yc\"x.h\"", "/Fp\"x.pch\""]);
        groups[1].Sources.ShouldBe(["a.cpp", "b.cpp"]);
    }

    [Theory]
    [InlineData("NotUsing")]
    [InlineData("")]
    public void Create_NoPrecompiledHeader_LeavesOutItsFile(string value)
    {
        // Setup
        var source = Source("a.cpp", ("PrecompiledHeader", value), ("PrecompiledHeaderFile", "x.h"), ("PrecompiledHeaderOutputFile", "x.pch"));

        // Act
        var group = CompilePlan.Create([source], Rules).ShouldHaveSingleItem();

        // Verify
        group.Options.ShouldBeEmpty();
    }

    [Fact]
    public void Create_ListingFile_NeedsListing()
    {
        // Setup
        var withListing = Source("a.cpp", ("AssemblerOutput", "All"), ("AssemblerListingLocation", "x"));

        // Act and verify
        CompilePlan.Create([Source("a.cpp", ("AssemblerOutput", "NoListing"), ("AssemblerListingLocation", "x"))], Rules)[0].Options.ShouldBeEmpty();
        CompilePlan.Create([withListing], Rules)[0].Options.ShouldBe(["/FAcs", "/Fa\"x\""]);
    }

    [Theory]
    [InlineData("a.c", "Default", "/TC")]
    [InlineData("a.C", "Default", "/TC")]
    [InlineData("a.cpp", "Default", "/TP")]
    [InlineData("a.c", "CompileAsCpp", "/TP")]
    public void Create_DefaultLanguage_FollowsExtension(string file, string compileAs, string expected)
    {
        CompilePlan.Create([Source(file, ("CompileAs", compileAs))], Rules)[0].Options.ShouldBe([expected]);
    }

    [Theory]
    [InlineData(@"Release\", @"Release\a.obj")]
    [InlineData("Release/", @"Release\a.obj")]
    [InlineData(@"Release\other.obj", @"Release\other.obj")]
    [InlineData("", "a.obj")]
    public void ObjectFile_FollowsObjectFileName(string setting, string expected)
    {
        Source("../../src/a.cpp", ("ObjectFileName", setting)).ObjectFile.ShouldBe(expected);
    }

    private static CompileSource Source(string path, params (string Name, string Value)[] settings)
    {
        return new CompileSource(path, settings.ToDictionary(setting => setting.Name, setting => setting.Value));
    }
}
