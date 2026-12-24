using System.Globalization;
using System.Text.Json;

namespace Xbox360Build.Logging;

/// <summary>What the build command tells the logger, which MSBuild creates in a process of its own.</summary>
/// <param name="Names">The name to show for each project, by the project file's full path.</param>
/// <param name="ResultFile">Where the logger writes each finished project.</param>
public sealed record ProjectLogOptions(DateTime Started, IReadOnlyDictionary<string, string> Names, string ResultFile)
{
    private const char Separator = '\t';

    public void Save(string file) => File.WriteAllText(file, JsonSerializer.Serialize(this));

    public static ProjectLogOptions Load(string file)
    {
        return JsonSerializer.Deserialize<ProjectLogOptions>(File.ReadAllText(file))
            ?? throw new InvalidDataException($"Not a logger's options: {file}");
    }

    public void WriteResult(string projectFile, ProjectResult result)
    {
        File.AppendAllText(ResultFile, $"{result.Outcome}{Separator}{result.Took?.Ticks}{Separator}{projectFile}\n");
    }

    public IReadOnlyDictionary<string, ProjectResult> ReadResults()
    {
        if (!File.Exists(ResultFile))
        {
            return new Dictionary<string, ProjectResult>();
        }

        return File.ReadLines(ResultFile)
                   .Select(line => line.Split(Separator, count: 3))
                   .ToDictionary(parts => parts[2], parts => new ProjectResult(Enum.Parse<ProjectOutcome>(parts[0]), ParseTime(parts[1])));
    }

    private static TimeSpan? ParseTime(string ticks)
    {
        if (ticks.Length == 0)
        {
            return null;
        }

        return TimeSpan.FromTicks(long.Parse(ticks, CultureInfo.InvariantCulture));
    }
}
