using Xbox360Build.CommandLines;
using Xbox360Build.Commands;
using Xbox360Build.Projects;

namespace Xbox360Build.Tests.Commands;

public sealed class CustomBuildTests : IDisposable
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string _directory = Directory.CreateTempSubdirectory("custom-build").FullName;

    [Fact]
    public void Create_SplitsFilesAndTranslatesCommand()
    {
        // Setup
        var settings = new Dictionary<string, string>
        {
            ["Command"]          = "\n  fxc \"/src/x/a.fx\"\n",
            ["Outputs"]          = @"/src/x/Out\a.fxobj; ;b.txt;",
            ["AdditionalInputs"] = @"..\common.h",
        };

        // Act
        var build = CustomBuild.Create(new ProjectItemSettings(@"Media\a.fx", settings), "/src/x");

        // Verify
        build.Command.ShouldBe(@"fxc ""C:\src\x\a.fx""");
        build.Outputs.ShouldBe(["/src/x/Out/a.fxobj", "/src/x/b.txt"]);
        build.Inputs.ShouldBe(["/src/x/Media/a.fx", "/src/common.h"]);
        build.LogEntry.Inputs.ShouldBe(@"C:\SRC\X\MEDIA\A.FX");
    }

    [Fact]
    public void IsUpToDate_NewerOutputAndSameCommand_IsTrue()
    {
        // Setup
        var build = CreateFiles(outputAge: 1);

        // Act and verify
        build.IsUpToDate([build.LogEntry]).ShouldBeTrue();
    }

    [Fact]
    public void IsUpToDate_ManyLinesReadBackFromTheLog_IsTrue()
    {
        // Setup
        var build = CreateFiles(outputAge: 1, command: "a\n\nb\n");
        var log = Path.Combine(_directory, "log.tlog");
        CommandLog.Write(log, [build.LogEntry]);

        // Act and verify
        build.IsUpToDate(CommandLog.Read(log)).ShouldBeTrue();
    }

    [Fact]
    public void IsUpToDate_OlderOutput_IsFalse()
    {
        // Setup
        var build = CreateFiles(outputAge: -1);

        // Act and verify
        build.IsUpToDate([build.LogEntry]).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(-1, false)]
    public void IsUpToDate_CopyWithItsTimeCutToSeconds_IsNotOlderThanItsSource(int secondsLater, bool expected)
    {
        // Setup
        // A copy keeps the time of its source, and a mounted Windows folder cuts off the fraction.
        var build = CreateFiles(outputAge: 0);
        File.SetLastWriteTimeUtc(build.Inputs[0], Start.AddMilliseconds(900));
        File.SetLastWriteTimeUtc(build.Outputs[0], Start.AddSeconds(secondsLater));

        // Act and verify
        build.IsUpToDate([build.LogEntry]).ShouldBe(expected);
    }

    [Fact]
    public void IsUpToDate_InputChangedShortlyAfterTheOutput_IsFalse()
    {
        // Setup
        var build = CreateFiles(outputAge: 0);
        File.SetLastWriteTimeUtc(build.Outputs[0], Start.AddMilliseconds(500));
        File.SetLastWriteTimeUtc(build.Inputs[0], Start.AddMilliseconds(900));

        // Act and verify
        build.IsUpToDate([build.LogEntry]).ShouldBeFalse();
    }

    [Fact]
    public void IsUpToDate_OtherOrUnknownCommand_IsFalse()
    {
        // Setup
        var build = CreateFiles(outputAge: 1);
        build.IsUpToDate([build.LogEntry]).ShouldBeTrue();

        // Act and verify
        build.IsUpToDate([build.LogEntry with { Command = "other" }]).ShouldBeFalse();
        build.IsUpToDate([]).ShouldBeFalse();
    }

    [Fact]
    public void IsUpToDate_MissingOutputOrInput_IsFalse()
    {
        // Setup
        var build = CreateFiles(outputAge: 1);
        var otherOutput = build with { Outputs = [.. build.Outputs, Path.Combine(_directory, "missing")] };
        var otherInput = build with { Inputs = [.. build.Inputs, Path.Combine(_directory, "missing")] };
        build.IsUpToDate([build.LogEntry]).ShouldBeTrue();

        // Act and verify
        otherOutput.IsUpToDate([build.LogEntry]).ShouldBeFalse();
        otherInput.IsUpToDate([build.LogEntry]).ShouldBeFalse();
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }

    private CustomBuild CreateFiles(int outputAge, string command = "make")
    {
        var input = Path.Combine(_directory, "in.txt");
        var output = Path.Combine(_directory, "out.txt");

        File.WriteAllText(input, "in");
        File.WriteAllText(output, "out");
        File.SetLastWriteTimeUtc(input, Start);
        File.SetLastWriteTimeUtc(output, Start.AddMinutes(outputAge));

        var settings = new Dictionary<string, string> { ["Command"] = command, ["Outputs"] = "out.txt" };
        return CustomBuild.Create(new ProjectItemSettings("in.txt", settings), _directory);
    }
}
