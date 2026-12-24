using Xbox360Build.Building;
using Xbox360Build.Logging;
using Xbox360Build.Terminal;

namespace Xbox360Build.Tests.Building;

public sealed class ResultTableTests
{
    [Fact]
    public void Create_ShowsWhatBecameOfEachProject()
    {
        // Setup
        (string, ProjectResult?)[] results =
        [
            ("Lib [old]", new ProjectResult(ProjectOutcome.Built, TimeSpan.FromSeconds(3))),
            ("App", new ProjectResult(ProjectOutcome.Failed, TimeSpan.FromSeconds(75))),
            ("Plugin", new ProjectResult(ProjectOutcome.Blocked, Took: null)),
            ("Tool", null),
        ];

        // Act
        var table = ResultTable.Create(results, ["Gone"]);

        // Verify
        using var output = new StringWriter();
        Screen.Create(output, useColor: false).WriteTable(table);

        const string Expected = """
            +------------------------------------------------------------------+
            | Project   | Result                                       |  Time |
            |-----------+----------------------------------------------+-------|
            | Lib [old] | built                                        | 00:03 |
            | App       | FAILED                                       | 01:15 |
            | Plugin    | not built, because a project it needs failed |       |
            | Tool      | not built                                    |       |
            | Gone      | left out, see step 1                         |       |
            +------------------------------------------------------------------+

            """;

        output.ToString().ShouldBe(Expected);
    }
}
