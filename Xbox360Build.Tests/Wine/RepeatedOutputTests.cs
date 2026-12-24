using Xbox360Build.Wine;

namespace Xbox360Build.Tests.Wine;

public sealed class RepeatedOutputTests
{
    private readonly List<string> _reported = [];
    private readonly RepeatedOutput _output;

    public RepeatedOutputTests() => _output = new RepeatedOutput(_reported.Add);

    [Fact]
    public void Add_SameQuestionWithoutEnd_IsStuckAndShownAFewTimes()
    {
        // Setup
        string[] question = ["Is 'x' a file", "or a folder?", "(F - File, D - Folder)"];

        // Act
        for (var index = 0; !_output.IsStuck; index++)
        {
            index.ShouldBeLessThan(2_000_000);
            _output.Add(question[index % question.Length]);
        }

        // Verify
        _reported.Count.ShouldBeInRange(question.Length, 1000);
    }

    [Fact]
    public void Add_ManyRepeatedLinesOfAWorkingProgram_AreCountedAndNotStuck()
    {
        // Act
        for (var index = 0; index < 5000; index++)
        {
            _output.Add("noise");
        }

        _output.Add("done");

        // Verify
        _output.IsStuck.ShouldBeFalse();
        _reported[^1].ShouldBe("done");
        _reported[^2].ShouldBe($"(repeated lines left out: {5000 - _reported.Count(line => line == "noise")})");
    }

    [Fact]
    public void Finish_NamesTheLinesLeftOut()
    {
        // Setup
        for (var index = 0; index < 5000; index++)
        {
            _output.Add("noise");
        }

        // Act
        _output.Finish();

        // Verify
        _reported[^1].ShouldBe($"(repeated lines left out: {5000 - _reported.Count(line => line == "noise")})");
    }
}
