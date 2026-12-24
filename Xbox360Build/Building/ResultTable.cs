using Spectre.Console;
using Xbox360Build.Logging;
using Xbox360Build.Terminal;

namespace Xbox360Build.Building;

/// <summary>Shows at the end of a build what became of each project.</summary>
public static class ResultTable
{
    /// <param name="results">The result of each project by its name, or null if the project never finished.</param>
    /// <param name="leftOut">The projects that should have been built but could not be.</param>
    public static Table Create(IEnumerable<(string Name, ProjectResult? Result)> results, IEnumerable<string> leftOut)
    {
        var table = new Table();
        table.AddColumn("Project");
        table.AddColumn("Result");
        table.AddColumn(new TableColumn("Time").RightAligned());

        foreach (var (name, result) in results)
        {
            var (text, style) = result?.Outcome switch
            {
                ProjectOutcome.Built   => ("built", Styles.Good),
                ProjectOutcome.Failed  => ("FAILED", Styles.Bad),
                ProjectOutcome.Blocked => ("not built, because a project it needs failed", Styles.Warning),
                _                      => ("not built", Styles.Warning),
            };

            var time = string.Empty;
            if (result?.Took is not null)
            {
                time = ElapsedTime.Format(result.Took.Value);
            }

            table.AddRow(new Text(name), new Text(text, style), new Text(time));
        }

        foreach (var name in leftOut)
        {
            table.AddRow(new Text(name), new Text("left out, see step 1", Styles.Warning), new Text(string.Empty));
        }

        return table;
    }
}
