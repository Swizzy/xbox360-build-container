using Xbox360Build.Logging;

namespace Xbox360Build.Tests.Logging;

public sealed class ProjectLogOptionsTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("project-log").FullName;

    [Fact]
    public void ReadResults_GivesWhatTheLoggerWrote()
    {
        // Setup
        var built = new ProjectResult(ProjectOutcome.Built, TimeSpan.FromMilliseconds(1234));
        var blocked = new ProjectResult(ProjectOutcome.Blocked, Took: null);

        var options = new ProjectLogOptions(DateTime.UtcNow, new Dictionary<string, string>(), Path.Combine(_directory, "results.txt"));
        options.ReadResults().ShouldBeEmpty();

        // Act
        options.WriteResult("/src/a b/å.vcxproj", built);
        options.WriteResult("/src/c.vcxproj", blocked);

        // Verify
        var results = options.ReadResults();
        results.Count.ShouldBe(2);
        results["/src/a b/å.vcxproj"].ShouldBe(built);
        results["/src/c.vcxproj"].ShouldBe(blocked);
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }
}
