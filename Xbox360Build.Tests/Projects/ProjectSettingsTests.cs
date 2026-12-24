using Xbox360Build.Projects;

namespace Xbox360Build.Tests.Projects;

public sealed class ProjectSettingsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("project-settings").FullName;

    [Fact]
    public void Load_KeepsSlashesAsWritten()
    {
        // Setup
        Directory.CreateDirectory(Path.Combine(_directory, "sub", "common"));
        File.WriteAllText(Path.Combine(_directory, "sub", "common", "extra.props"), """
            <Project>
              <PropertyGroup><FromImport>..\..\import\</FromImport></PropertyGroup>
            </Project>
            """);

        var file = Write("""
            <Project>
              <PropertyGroup>
                <Common>.\common\</Common>
                <Sdk>C:\Some Folder\SDK</Sdk>
                <SdkFolder Condition="!HasTrailingSlash('$(Sdk)')">$(Sdk)\</SdkFolder>
                <SdkAgain Condition="!HasTrailingSlash('$(SdkFolder)')">$(SdkFolder)\</SdkAgain>
                <Libraries>$(SdkFolder)\lib\xbox;..\..\lib;../../lib</Libraries>
                <Registry>x$(Registry:HKEY_LOCAL_MACHINE\SOFTWARE\Nothing@Name)</Registry>
                <Percent>100%25\</Percent>
              </PropertyGroup>
              <Import Project="$(Common)\extra.props" />
              <ItemDefinitionGroup>
                <ClCompile>
                  <ObjectFileName>Release\</ObjectFileName>
                  <Folders>../../include;..\..\include</Folders>
                </ClCompile>
                <Lib><OutputFile>$(SdkFolder)x.lib</OutputFile></Lib>
              </ItemDefinitionGroup>
              <ItemGroup>
                <ClCompile Include="..\source\a.c" />
                <ClCompile Include="../source/b.c;$(FromImport)c.c"><ObjectFileName>..\tmp\</ObjectFileName></ClCompile>
              </ItemGroup>
            </Project>
            """);

        // Act
        var settings = ProjectSettings.Load(file, new Dictionary<string, string>());

        // Verify
        settings.Property("Libraries").ShouldBe(@"C:\Some Folder\SDK\\lib\xbox;..\..\lib;../../lib");
        settings.Property("SdkAgain").ShouldBe(string.Empty);
        settings.Property("Registry").ShouldBe("x");
        settings.Property("Percent").ShouldBe(@"100%\");
        settings.Property("FromImport").ShouldBe(@"..\..\import\");
        settings.Definition("Lib")["OutputFile"].ShouldBe(@"C:\Some Folder\SDK\x.lib");

        var sources = settings.Items("ClCompile");
        sources.Select(source => source.Path).ShouldBe([@"..\source\a.c", "../source/b.c", @"..\..\import\c.c"]);
        sources[0].Settings["ObjectFileName"].ShouldBe(@"Release\");
        sources[0].Settings["Folders"].ShouldBe(@"../../include;..\..\include");
        sources[1].Settings["ObjectFileName"].ShouldBe(@"..\tmp\");
    }

    [Fact]
    public void Items_FileNamePartsFollowWindowsRules()
    {
        // Setup
        var file = Write("""
            <Project>
              <ItemDefinitionGroup><CustomBuild><Message>Build %(Identity)</Message></CustomBuild></ItemDefinitionGroup>
              <ItemGroup>
                <CustomBuild Include="Media\Effects\a.b.fx">
                  <Command>x "%(FullPath)" %(FileName)|%(CustomBuild.Extension)|%(RelativeDir)|%(RootDir)|%(Directory) %%i</Command>
                </CustomBuild>
              </ItemGroup>
            </Project>
            """);

        // Act
        var settings = ProjectSettings.Load(file, new Dictionary<string, string>());

        // Verify
        var folder = Xbox360Build.Wine.WinePath.ToWindows(Path.Combine(_directory, "sub"));

        var item = settings.Items("CustomBuild").ShouldHaveSingleItem().Settings;

        item["Message"].ShouldBe(@"Build Media\Effects\a.b.fx");
        var expected = $@"x ""{folder}\Media\Effects\a.b.fx"" a.b|.fx|Media\Effects\|{folder[..3]}|{folder[3..]}\Media\Effects\ %%i";
        item["Command"].ShouldBe(expected);
        settings.Definition("CustomBuild")["Message"].ShouldBe("Build ");
    }

    [Fact]
    public void Load_UsesGlobalPropertiesAndLeavesFileAlone()
    {
        // Setup
        const string Project = """
            <Project>
              <PropertyGroup>
                <Folder Condition="'$(Configuration)' == 'Release'">$(SolutionDir)a\b</Folder>
              </PropertyGroup>
            </Project>
            """;

        var file = Write(Project);
        var properties = new Dictionary<string, string>
        {
            ["Configuration"] = "Release",
            ["SolutionDir"]   = "/src/",
        };

        // Act
        var settings = ProjectSettings.Load(file, properties);

        // Verify
        settings.Property("Folder").ShouldBe(@"/src/a\b");
        settings.Property("NotSet").ShouldBe(string.Empty);
        File.ReadAllText(file).ShouldBe(Project);
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }

    private string Write(string project)
    {
        var path = Path.Combine(_directory, "sub", "test.vcxproj");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, project);

        return path;
    }
}
