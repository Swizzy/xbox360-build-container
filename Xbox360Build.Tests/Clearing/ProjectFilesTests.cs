using Xbox360Build.Clearing;
using Xbox360Build.Projects;

namespace Xbox360Build.Tests.Clearing;

/// <summary>Which files count as a project's own output, and which as its input.</summary>
public sealed class ProjectFilesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("project-files").FullName;

    [Fact]
    public void Outputs_Library_AreItsObjectsPdbHeaderAndLibrary()
    {
        // Setup
        var project = Load("StaticLibrary", """
            <ItemDefinitionGroup>
              <Link><OutputFile>out\x.exe</OutputFile><ImportLibrary>out\x.lib</ImportLibrary><GenerateDebugInformation>true</GenerateDebugInformation><ProgramDatabaseFile>out\x.pdb</ProgramDatabaseFile></Link>
              <ImageXex><ImageXexOutput>out\x.xex</ImageXexOutput></ImageXex>
            </ItemDefinitionGroup>
            <ItemGroup>
              <ClCompile Include="a.cpp" />
              <ClCompile Include="pch.cpp"><PrecompiledHeader>Create</PrecompiledHeader></ClCompile>
              <ClCompile Include="off.cpp"><ExcludedFromBuild>true</ExcludedFromBuild></ClCompile>
            </ItemGroup>
            """);

        // Act and verify
        AssertFiles(["obj/a.obj", "obj/pch.obj", "obj/vc100.pdb", "obj/x.pch", "out/lib.lib"], ProjectFiles.Outputs(project));
    }

    [Fact]
    public void Outputs_FilesThatTheSettingsDoNotAskFor_AreNotNamed()
    {
        // Setup
        var project = Load("DynamicLibrary", """
            <ItemDefinitionGroup>
              <ClCompile><DebugInformationFormat>OldStyle</DebugInformationFormat></ClCompile>
              <Link><OutputFile>out\x.dll</OutputFile><ProgramDatabaseFile>out\x.pdb</ProgramDatabaseFile><MapFileName>out\x.map</MapFileName><ImportLibrary>out\x.lib</ImportLibrary></Link>
            </ItemDefinitionGroup>
            <ItemGroup><ClCompile Include="a.cpp" /></ItemGroup>
            """);

        Write("out/x.lib");

        // Act and verify
        AssertFiles(["obj/a.obj", "out/x.dll"], ProjectFiles.Outputs(project));
    }

    [Fact]
    public void Outputs_FilesThatTheSettingsAskFor_AreNamed()
    {
        // Setup
        var project = Load("Application", """
            <ItemDefinitionGroup>
              <ClCompile><MinimalRebuild>true</MinimalRebuild></ClCompile>
              <Link>
                <OutputFile>out\x.exe</OutputFile><ProgramDatabaseFile>out\x.pdb</ProgramDatabaseFile><ImportLibrary>out\x.lib</ImportLibrary>
                <GenerateDebugInformation>true</GenerateDebugInformation><GenerateMapFile>true</GenerateMapFile><LinkIncremental>true</LinkIncremental>
              </Link>
              <ImageXex><ImageXexOutput>out\x.xex</ImageXexOutput></ImageXex>
            </ItemDefinitionGroup>
            <ItemGroup><ClCompile Include="a.cpp" /></ItemGroup>
            """);

        Write("out/x.exp");

        string[] expected =
        [
            "obj/a.obj",
            "obj/vc100.idb",
            "obj/vc100.pdb",
            "out/x.exe",
            "out/x.exp",
            "out/x.ilk",
            "out/x.lib",
            "out/x.map",
            "out/x.pdb",
            "out/x.xex",
        ];

        // Act and verify
        AssertFiles(expected, ProjectFiles.Outputs(project));
    }

    [Fact]
    public void CommandOutputs_AreThoseOfActiveCommands()
    {
        // Setup
        var project = Load("Utility", """
            <ItemDefinitionGroup><CustomBuildStep><Command>make</Command><Outputs>step.txt</Outputs></CustomBuildStep></ItemDefinitionGroup>
            <ItemGroup>
              <ClCompile Include="a.cpp" />
              <CustomBuild Include="a.txt"><Command>copy</Command><Outputs>gen\a.h;gen\b.h</Outputs></CustomBuild>
              <CustomBuild Include="b.txt"><Command>copy</Command><Outputs>off.h</Outputs><ExcludedFromBuild>true</ExcludedFromBuild></CustomBuild>
              <CustomBuild Include="c.txt"><Outputs>nothing.h</Outputs></CustomBuild>
            </ItemGroup>
            """);

        // Act and verify
        AssertFiles(["gen/a.h", "gen/b.h", "step.txt"], ProjectFiles.CommandOutputs(project));
        ProjectFiles.Outputs(project).ShouldBeEmpty();
    }

    [Fact]
    public void Inputs_AreItemsExtraInputsAndTheProjectItself()
    {
        // Setup
        Write("extra.props", "<Project />");
        var project = Load("DynamicLibrary", """
            <Import Project="extra.props" />
            <ItemDefinitionGroup>
              <ClCompile><ForcedIncludeFiles>force.h;%(ForcedIncludeFiles)</ForcedIncludeFiles></ClCompile>
              <Link><ModuleDefinitionFile>x.def</ModuleDefinitionFile></Link>
              <ImageXex><ConfigurationFile>x.xml</ConfigurationFile></ImageXex>
              <CustomBuildStep><Inputs>step.in</Inputs></CustomBuildStep>
            </ItemDefinitionGroup>
            <ItemGroup>
              <ClCompile Include="off.cpp"><ExcludedFromBuild>true</ExcludedFromBuild></ClCompile>
              <None Include="Release\prebuilt.lib" />
              <CustomBuild Include="a.txt"><AdditionalInputs>more.txt</AdditionalInputs></CustomBuild>
            </ItemGroup>
            """);

        // Act
        var inputs = ProjectFiles.Inputs(project).Select(file => Path.GetRelativePath(_folder, file)).ToList();

        // Verify
        string[] expected =
        [
            "x.vcxproj",
            "extra.props",
            "force.h",
            "x.def",
            "x.xml",
            "step.in",
            "off.cpp",
            "Release/prebuilt.lib",
            "a.txt",
            "more.txt",
        ];

        inputs.ShouldBe(expected, ignoreOrder: true);
    }

    [Fact]
    public void InputList_ProjectThatMSBuildCannotRead_ProtectsEveryNameInItsText()
    {
        // Setup
        Write("old.vcproj", """<VisualStudioProject><File RelativePath=".\lib\Färdig.lib" /></VisualStudioProject>""");
        var inputs = new InputList();

        // Act
        inputs.Add("Old", Path.Combine(_folder, "old.vcproj"), new Dictionary<string, string>());

        // Verify
        inputs.FindUser(Path.Combine(_folder, "lib/färdig.lib")).ShouldBe("Old");
        inputs.FindUser(Path.Combine(_folder, "lib/other.lib")).ShouldBeNull();
    }

    [Fact]
    public void InputList_ProjectWithMissingImport_StillProtectsItsItems()
    {
        // Setup
        Write("pc.vcxproj", """
            <Project>
              <Import Project="C:\Missing\pc.props" />
              <ItemGroup><None Include="lib\*.lib" /></ItemGroup>
            </Project>
            """);

        Write("lib/ready.lib");
        var inputs = new InputList();

        // Act
        inputs.Add("Pc", Path.Combine(_folder, "pc.vcxproj"), new Dictionary<string, string>());

        // Verify
        inputs.FindUser(Path.Combine(_folder, "lib/Ready.lib")).ShouldBe("Pc");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_folder, recursive: true);
    }

    private ProjectSettings Load(string type, string content)
    {
        Write("x.vcxproj", $"""
            <Project>
              <PropertyGroup><ConfigurationType>{type}</ConfigurationType></PropertyGroup>
              <ItemDefinitionGroup>
                <ClCompile>
                  <ObjectFileName>obj\</ObjectFileName>
                  <DebugInformationFormat>ProgramDatabase</DebugInformationFormat>
                  <ProgramDataBaseFileName>obj\vc100.pdb</ProgramDataBaseFileName>
                  <PrecompiledHeaderOutputFile>obj\x.pch</PrecompiledHeaderOutputFile>
                </ClCompile>
                <Lib><OutputFile>out\lib.lib</OutputFile></Lib>
              </ItemDefinitionGroup>
              {content}
            </Project>
            """);

        return ProjectSettings.Load(Path.Combine(_folder, "x.vcxproj"), new Dictionary<string, string>());
    }

    private void AssertFiles(IEnumerable<string> expected, IEnumerable<string> actual)
    {
        actual.Select(file => Path.GetRelativePath(_folder, file)).Distinct().Order(StringComparer.Ordinal).ShouldBe(expected);
    }

    private void Write(string path, string content = "content")
    {
        var file = Path.Combine(_folder, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, content);
    }
}
