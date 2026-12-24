using System.Text.RegularExpressions;

namespace Xbox360Build.Solutions;

/// <summary>Changes the text of a solution so that it builds the projects that can be built here.</summary>
public static partial class SolutionFilter
{
    public const string Platform = "Xbox 360";

    private const string SolutionFolderType = "{2150E333-8FDC-42A3-9474-1A3956D46DE8}";
    private const string ProjectExtension = ".vcxproj";
    private const string OldProjectExtension = ".vcproj";
    private const string ActiveKey = "ActiveCfg";
    private const string BuildKey = "Build.0";

    /// <param name="includeDisabled">Also build the projects that the solution switches off in this configuration.</param>
    /// <param name="findProject">
    /// Gets a project file's path relative to the solution, and gives the path that the new solution uses, or null
    /// if there is no such file.
    /// </param>
    /// <exception cref="InvalidDataException">The solution has no such configuration for the console.</exception>
    public static FilteredSolution Create(string solutionText,
                                          string configuration,
                                          bool includeDisabled,
                                          Func<string, string?> findProject)
    {
        // Every line keeps its own line end.
        var lines = LineWithEnd().Matches(solutionText).Select(match => match.Value).ToList();

        var knownConfiguration = FindConfiguration(lines, configuration);

        var projects = new List<SolutionProject>();
        var leftOut = new List<LeftOutProject>();
        var disabled = new List<SolutionProject>();
        var removedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var newNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var enabledIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var match in lines.Select(line => ProjectLine().Match(line)).Where(match => match.Success))
        {
            if (match.Groups["type"].Value.Equals(SolutionFolderType, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var id = match.Groups["id"].Value;
            var active = FindValue(lines, id, knownConfiguration, ActiveKey);
            var build = FindValue(lines, id, knownConfiguration, BuildKey);
            var project = new SolutionProject(match.Groups["name"].Value, match.Groups["path"].Value.Replace('\\', '/'), active);

            var isForConsole = active is not null && active.EndsWith($"|{Platform}", StringComparison.OrdinalIgnoreCase);
            var isAdded = build is null && includeDisabled && isForConsole;
            var isWanted = build is not null || isAdded;

            var path = findProject(project.Path);
            var problem = FindProblem(project, path, active, isWanted && !isForConsole);
            if (path is not null && path != project.Path)
            {
                newNames[id] = path;
                project = project with { Path = path };
            }

            if (problem is not null)
            {
                leftOut.Add(new LeftOutProject(project, problem, isWanted));
                removedIds.Add(id);
                continue;
            }

            if (isAdded)
            {
                enabledIds.Add(id);
            }

            if (isWanted)
            {
                projects.Add(project);
            }
            else
            {
                disabled.Add(project);
            }
        }

        var text = string.Concat(Rewrite(lines, knownConfiguration, removedIds, newNames, enabledIds));
        return new FilteredSolution(text, knownConfiguration, projects, leftOut, disabled);
    }

    private static string? FindProblem(SolutionProject project, string? path, string? active, bool isForOtherPlatform)
    {
        var extension = System.IO.Path.GetExtension(project.Path);
        if (extension.Equals(OldProjectExtension, StringComparison.OrdinalIgnoreCase))
        {
            return "is a project from before Visual Studio 2010. Open the solution in Visual Studio 2010 once to convert it";
        }

        if (!extension.Equals(ProjectExtension, StringComparison.OrdinalIgnoreCase))
        {
            return $"is not a C++ project ({ProjectExtension})";
        }

        if (path is null)
        {
            return $"has no project file: {project.Path} was not found";
        }

        if (isForOtherPlatform)
        {
            return $"is built for '{active}' in this configuration, and only {Platform} is supported";
        }

        return null;
    }

    private static string FindConfiguration(List<string> lines, string configuration)
    {
        var known = lines.SkipWhile(line => !line.Contains("GlobalSection(SolutionConfigurationPlatforms)", StringComparison.Ordinal))
                         .Skip(1)
                         .TakeWhile(line => !line.Contains("EndGlobalSection", StringComparison.Ordinal))
                         .Select(line => line.Split('=')[0].Trim().Split('|'))
                         .Where(parts => parts is [_, string platform] && platform.Equals(Platform, StringComparison.OrdinalIgnoreCase))
                         .Select(parts => parts[0])
                         .Order(StringComparer.Ordinal)
                         .ToList();

        if (known.Count == 0)
        {
            throw new InvalidDataException($"The solution has no configuration for the platform '{Platform}', so there is nothing to build here.");
        }

        return known.Find(name => name.Equals(configuration, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"The solution has no configuration '{configuration}'. "
                                            + $"Choose one of these with --configuration: {string.Join(", ", known)}.");
    }

    private static string? FindValue(List<string> lines, string id, string configuration, string key)
    {
        var start = $"{id}.{configuration}|{Platform}.{key}";
        return lines.Select(line => line.Split('=', count: 2, StringSplitOptions.TrimEntries))
                    .Where(parts => parts.Length > 1 && parts[0].Equals(start, StringComparison.OrdinalIgnoreCase))
                    .Select(parts => parts[1])
                    .FirstOrDefault();
    }

    private static IEnumerable<string> Rewrite(List<string> lines,
                                               string configuration,
                                               HashSet<string> removedIds,
                                               Dictionary<string, string> newNames,
                                               HashSet<string> enabledIds)
    {
        var isInRemovedProject = false;
        foreach (var line in lines)
        {
            var project = ProjectLine().Match(line);
            if (project.Success)
            {
                isInRemovedProject = removedIds.Contains(project.Groups["id"].Value);
            }

            if (isInRemovedProject)
            {
                isInRemovedProject = line.Trim() != "EndProject";
                continue;
            }

            if (project.Success && newNames.TryGetValue(project.Groups["id"].Value, out var name))
            {
                var path = project.Groups["path"];
                yield return $"{line[..path.Index]}{name.Replace('/', '\\')}{line[(path.Index + path.Length)..]}";
                continue;
            }

            // Settings, dependencies and folders name a project at the start of the line.
            var id = StartingId().Match(line).Groups[1].Value;
            if (removedIds.Contains(id))
            {
                continue;
            }

            yield return line;

            var activeEntry = $".{configuration}|{Platform}.{ActiveKey}";
            var entry = line.IndexOf(activeEntry, StringComparison.OrdinalIgnoreCase);
            if (enabledIds.Contains(id) && entry >= 0)
            {
                var key = entry + activeEntry.Length - ActiveKey.Length;
                yield return $"{line[..key]}{BuildKey}{line[(key + ActiveKey.Length)..]}";
            }
        }
    }

    [GeneratedRegex(@"[^\n]*\n|[^\n]+$")]
    private static partial Regex LineWithEnd();

    [GeneratedRegex("""^\s*Project\("(?<type>[^"]*)"\)\s*=\s*"(?<name>[^"]*)"\s*,\s*"(?<path>[^"]*)"\s*,\s*"(?<id>[^"]*)""", RegexOptions.IgnoreCase)]
    private static partial Regex ProjectLine();

    [GeneratedRegex(@"^\s*(\{[^}]*\})")]
    private static partial Regex StartingId();
}
