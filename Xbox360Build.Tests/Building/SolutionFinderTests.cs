using Xbox360Build.Building;

namespace Xbox360Build.Tests.Building;

public sealed class SolutionFinderTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("solution-finder").FullName;

    [Fact]
    public void Find_OneSolution_IsFound()
    {
        // Setup
        Write("App.SLN");

        // Act and verify
        SolutionFinder.Find(_root, name: null).ShouldBe("App.SLN");
    }

    [Fact]
    public void Find_NoSolution_SaysWhichFolderToGive()
    {
        // Act
        var error = Should.Throw<InvalidDataException>(() => SolutionFinder.Find(_root, name: null));

        // Verify
        error.Message.ShouldBe("The project folder has no .sln file. Give the folder that contains the whole project. "
                             + "If the .sln file is in a folder below it, add --solution <folder/name.sln>.");
    }

    [Fact]
    public void Find_SeveralSolutions_AsksForOne()
    {
        // Setup
        Write("A.sln");
        Write("B.sln");

        // Act
        var error = Should.Throw<InvalidDataException>(() => SolutionFinder.Find(_root, name: null));

        // Verify
        error.Message.ShouldBe("The project folder has several .sln files: A.sln, B.sln. Choose one with --solution <name.sln>.");
        SolutionFinder.Find(_root, "b.sln").ShouldBe("B.sln");
    }

    [Fact]
    public void Find_NamedSolutionInSubfolder_IsFound()
    {
        // Setup
        Write("vs2010/App.sln");

        // Act and verify
        SolutionFinder.Find(_root, "vs2010/App.sln").ShouldBe("vs2010/App.sln");
    }

    [Theory]
    [InlineData("gone.sln")]
    [InlineData("../other.sln")]
    public void Find_NamedSolutionThatIsNotInTheFolder_IsNamed(string name)
    {
        // Act
        var error = Should.Throw<InvalidDataException>(() => SolutionFinder.Find(_root, name));

        // Verify
        error.Message.ShouldBe($"There is no solution '{name}' in the project folder. Give its path relative to that folder.");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_root, recursive: true);
    }

    private void Write(string path)
    {
        var file = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, string.Empty);
    }
}
