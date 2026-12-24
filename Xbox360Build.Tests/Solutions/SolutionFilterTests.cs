using Xbox360Build.Solutions;

namespace Xbox360Build.Tests.Solutions;

public sealed class SolutionFilterTests
{
    private const string AppId = "{11111111-0000-0000-0000-000000000000}";
    private const string LibId = "{22222222-0000-0000-0000-000000000000}";
    private const string PluginId = "{33333333-0000-0000-0000-000000000000}";
    private const string PluginBuildLine = PluginId + ".Release|Xbox 360.Build.0 = Release_LTCG|Xbox 360";

    // The app depends on the library, and the plugin is switched off in Release.
    private const string Solution = $$"""

        Microsoft Visual Studio Solution File, Format Version 11.00
        # Visual Studio 2010
        Project("{8BC9CEB8-8B4A-11D0-8D11-00A0C91BC942}") = "App", "App\App.vcxproj", "{{AppId}}"
        	ProjectSection(ProjectDependencies) = postProject
        		{{LibId}} = {{LibId}}
        	EndProjectSection
        EndProject
        Project("{8BC9CEB8-8B4A-11D0-8D11-00A0C91BC942}") = "Lib", "Lib\Lib.vcxproj", "{{LibId}}"
        EndProject
        Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "Plugins", "Plugins", "{44444444-0000-0000-0000-000000000000}"
        EndProject
        Project("{8BC9CEB8-8B4A-11D0-8D11-00A0C91BC942}") = "Plugin", "Plugin\Plugin.vcxproj", "{{PluginId}}"
        EndProject
        Global
        	GlobalSection(SolutionConfigurationPlatforms) = preSolution
        		Debug|Xbox 360 = Debug|Xbox 360
        		Release|Win32 = Release|Win32
        		Release|Xbox 360 = Release|Xbox 360
        	EndGlobalSection
        	GlobalSection(ProjectConfigurationPlatforms) = postSolution
        		{{AppId}}.Release|Xbox 360.ActiveCfg = Release|Xbox 360
        		{{AppId}}.Release|Xbox 360.Build.0 = Release|Xbox 360
        		{{LibId}}.Release|Xbox 360.ActiveCfg = Release|Xbox 360
        		{{LibId}}.Release|Xbox 360.Build.0 = Release|Xbox 360
        		{{PluginId}}.Release|Xbox 360.ActiveCfg = Release_LTCG|Xbox 360
        	EndGlobalSection
        	GlobalSection(NestedProjects) = preSolution
        		{{LibId}} = {44444444-0000-0000-0000-000000000000}
        	EndGlobalSection
        EndGlobal
        """;

    [Fact]
    public void Create_NothingToChange_KeepsTheText()
    {
        // Act
        var result = SolutionFilter.Create(Solution, "Release", includeDisabled: false, path => path);

        // Verify
        result.Text.ShouldBe(Solution);
        result.Projects.Select(project => project.Name).ShouldBe(["App", "Lib"]);
        result.Disabled.Select(project => project.Name).ShouldBe(["Plugin"]);
        result.Disabled[0].Configuration.ShouldBe("Release_LTCG|Xbox 360");
        result.LeftOut.ShouldBeEmpty();
    }

    [Fact]
    public void Create_MissingProjectFile_IsLeftOutAndNamed()
    {
        // Act
        var result = SolutionFilter.Create(Solution, "Release", includeDisabled: false, FindAllBut("Lib/Lib.vcxproj"));

        // Verify
        var leftOut = result.LeftOut.ShouldHaveSingleItem();
        leftOut.Project.Name.ShouldBe("Lib");
        leftOut.WasWanted.ShouldBeTrue();
        result.Text.ShouldBe(WithoutLib(Solution));
        result.Projects.Select(project => project.Name).ShouldBe(["App"]);
    }

    [Fact]
    public void Create_MissingProjectThatIsDisabled_WasNotWanted()
    {
        // Act
        var result = SolutionFilter.Create(Solution, "Release", includeDisabled: false, FindAllBut("Plugin/Plugin.vcxproj"));

        // Verify
        result.LeftOut.ShouldHaveSingleItem().WasWanted.ShouldBeFalse();
        result.Disabled.ShouldBeEmpty();
    }

    [Fact]
    public void Create_IncludeDisabled_AddsBuildLineWithTheActiveConfiguration()
    {
        // Setup
        SolutionFilter.Create(Solution, "Release", includeDisabled: false, path => path).Text.ShouldBe(Solution);

        // Act
        var result = SolutionFilter.Create(Solution, "Release", includeDisabled: true, path => path);

        // Verify
        result.Text.ShouldBe(WithPlugin(Solution));
        result.Projects.Select(project => project.Name).ShouldBe(["App", "Lib", "Plugin"]);
        result.Disabled.ShouldBeEmpty();
    }

    [Fact]
    public void Create_ProjectFileInOtherCase_GetsTheNameOnDisk()
    {
        // Act
        var result = SolutionFilter.Create(Solution, "Release", includeDisabled: false, path => path.Replace("App/App", "app/APP"));

        // Verify
        result.Text.ShouldBe(Solution.Replace(@"App\App.vcxproj", @"app\APP.vcxproj"));
        result.Projects[0].Path.ShouldBe("app/APP.vcxproj");
    }

    [Fact]
    public void Create_ConfigurationInOtherCase_IsFoundAndSpelledLikeTheSolution()
    {
        SolutionFilter.Create(Solution, "RELEASE", includeDisabled: false, path => path).Configuration.ShouldBe("Release");
    }

    [Fact]
    public void Create_UnknownConfiguration_ListsTheOnesForTheConsole()
    {
        // Act
        var error = Should.Throw<InvalidDataException>(() => SolutionFilter.Create(Solution, "Relase", includeDisabled: false, path => path));

        // Verify
        error.Message.ShouldBe("The solution has no configuration 'Relase'. Choose one of these with --configuration: Debug, Release.");
    }

    [Fact]
    public void Create_SolutionWithoutTheConsolePlatform_SaysSo()
    {
        // Setup
        var solution = Solution.Replace("Xbox 360", "x64");

        // Act
        var error = Should.Throw<InvalidDataException>(() => SolutionFilter.Create(solution, "Release", includeDisabled: false, path => path));

        // Verify
        error.Message.ShouldBe("The solution has no configuration for the platform 'Xbox 360', so there is nothing to build here.");
    }

    [Fact]
    public void Create_ProjectForAnotherPlatform_IsLeftOut()
    {
        // Setup
        var solution = Solution.Replace("360.Build.0 = Release|Xbox 360", "360.Build.0 = Release|Win32")
                               .Replace("360.ActiveCfg = Release|Xbox 360", "360.ActiveCfg = Release|Win32");

        // Act
        var result = SolutionFilter.Create(solution, "Release", includeDisabled: true, path => path);

        // Verify
        result.LeftOut.Select(leftOut => leftOut.Project.Name).ShouldBe(["App", "Lib"]);
        result.LeftOut[0].Reason.ShouldBe("is built for 'Release|Win32' in this configuration, and only Xbox 360 is supported");
    }

    [Fact]
    public void Create_VisualStudio2008Project_SaysThatItMustBeConverted()
    {
        // Act
        var result = SolutionFilter.Create(Solution.Replace("Lib.vcxproj", "Lib.vcproj"), "Release", includeDisabled: false, path => path);

        // Verify
        var reason = result.LeftOut.ShouldHaveSingleItem().Reason;
        reason.ShouldBe("is a project from before Visual Studio 2010. Open the solution in Visual Studio 2010 once to convert it");
    }

    [Fact]
    public void Create_WindowsLineEnds_AreKept()
    {
        // Setup
        var solution = Solution.ReplaceLineEndings("\r\n");

        // Act
        var result = SolutionFilter.Create(solution, "Release", includeDisabled: true, FindAllBut("Lib/Lib.vcxproj"));

        // Verify
        result.Text.ShouldBe(WithPlugin(WithoutLib(Solution)).ReplaceLineEndings("\r\n"));
    }

    private static Func<string, string?> FindAllBut(string missing)
    {
        return path =>
        {
            if (path == missing)
            {
                return null;
            }

            return path;
        };
    }

    private static string WithoutLib(string solution)
    {
        const string Project = $$"""
            Project("{8BC9CEB8-8B4A-11D0-8D11-00A0C91BC942}") = "Lib", "Lib\Lib.vcxproj", "{{LibId}}"
            EndProject

            """;

        var otherLines = solution.Replace(Project, string.Empty).Split('\n').Where(line => !line.Contains(LibId));
        return string.Join('\n', otherLines);
    }

    private static string WithPlugin(string solution)
    {
        const string ActiveLine = PluginId + ".Release|Xbox 360.ActiveCfg = Release_LTCG|Xbox 360";
        return solution.Replace(ActiveLine, $"{ActiveLine}\n\t\t{PluginBuildLine}");
    }
}
