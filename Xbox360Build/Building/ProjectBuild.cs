using System.Diagnostics;
using System.Text;
using Microsoft.Build.Evaluation;
using Microsoft.Build.Exceptions;
using Xbox360Build.Clearing;
using Xbox360Build.Logging;
using Xbox360Build.Projects;
using Xbox360Build.Solutions;
using Xbox360Build.Tasks;
using Xbox360Build.Terminal;
using Xbox360Build.Wine;
using Xbox360Build.Xdk;

namespace Xbox360Build.Building;

/// <summary>The build command: builds a solution in the user's project folder, which is mounted in the container.</summary>
public sealed class ProjectBuild
{
    private const string ProjectFolder = "/src";
    private const string XdkDirectory = "/xdk";
    private const string LoggerAssembly = "/opt/xbox360-build/Xbox360Build.dll";
    private const int MaximumNamedFiles = 10;
    private const int Failure = 1;

    // The files people look for come first in the list of results.
    private static readonly string[] MainExtensions = [".xex", ".exe", ".dll", ".xzp", ".lib"];

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    private readonly BuildOptions _options;
    private readonly DateTime _started = DateTime.UtcNow;
    private readonly BuildOutput _output;
    private readonly string _workFolder = Directory.CreateTempSubdirectory("xbox360-build").FullName;

    private ProjectBuild(BuildOptions options)
    {
        _options = options;
        _output = new BuildOutput(options.LogFile, _started);
    }

    /// <summary>Gives the exit code: 0 only when every project was built.</summary>
    public static int Run(BuildOptions options)
    {
        if (options.LogFile is not null)
        {
            File.WriteAllText(options.LogFile, string.Empty);
        }

        return new ProjectBuild(options).Run();
    }

    private int Run()
    {
        try
        {
            return RunSteps();
        }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            _output.Line($"Error: {error.Message}", Styles.Bad);
            return Failure;
        }
    }

    private int RunSteps()
    {
        _output.Step("Checking the XDK and the solution ...");
        if (!File.Exists(Path.Combine(XdkDirectory, XdkInstaller.CompleteMarker)))
        {
            throw new InvalidDataException("The XDK is not set up, or its setup did not finish. Run the setup-xdk script first.");
        }

        var solutionPath = SolutionFinder.Find(ProjectFolder, _options.Solution);
        var solution = ReadSolution(solutionPath);
        Report(solutionPath, solution);

        _output.Step("Deleting the results of earlier builds ...");
        var properties = SolutionProperties(Path.Combine(ProjectFolder, solutionPath));
        var outputs = ClearOldOutput(solution, properties);

        _output.Step($"Building {Count(solution.Projects.Count, "project")}. The first line can take a minute or more ...");
        if (!Build(solution, properties))
        {
            return Failure;
        }

        return ReportResults(solution, outputs);
    }

    private FilteredSolution ReadSolution(string solutionPath)
    {
        var content = File.ReadAllBytes(Path.Combine(ProjectFolder, solutionPath));

        string text;
        try
        {
            text = StrictUtf8.GetString(content).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            // Visual Studio writes the computer's code page when it can.
            text = Encoding.Latin1.GetString(content);
        }

        var folder = Path.GetFullPath(Path.GetDirectoryName(solutionPath)!, ProjectFolder);
        return SolutionFilter.Create(text, _options.Configuration, _options.IncludeDisabled, path => FindProject(folder, path));
    }

    /// <summary>Gives the full path of a project file, also when the solution spells it in another case.</summary>
    private static string? FindProject(string solutionFolder, string path)
    {
        var file = LinuxFile.FindSpelling(ProjectFolder, Path.GetFullPath(path, solutionFolder));
        if (file is null)
        {
            return null;
        }

        return Path.Combine(ProjectFolder, file);
    }

    /// <summary>
    /// The properties that MSBuild takes from the solution's path. The solution it gets here is a changed one in
    /// another folder, but projects use these in paths and commands.
    /// </summary>
    private static Dictionary<string, string> SolutionProperties(string solutionFile)
    {
        return new Dictionary<string, string>
        {
            ["SolutionDir"]      = $"{Path.GetDirectoryName(solutionFile)}/",
            ["SolutionPath"]     = solutionFile,
            ["SolutionFileName"] = Path.GetFileName(solutionFile),
            ["SolutionName"]     = Path.GetFileNameWithoutExtension(solutionFile),
            ["SolutionExt"]      = Path.GetExtension(solutionFile),
        };
    }

    private void Report(string solutionPath, FilteredSolution solution)
    {
        _output.Detail($"{solutionPath}, configuration {solution.Configuration}: {Count(solution.Projects.Count, "project")} to build");
        if (solution.Disabled.Count > 0)
        {
            var names = string.Join(", ", solution.Disabled.Select(project => project.Name));
            if (_options.IncludeDisabled)
            {
                _output.Detail($"Not built, because they have no setting for this configuration on the {SolutionFilter.Platform}: {names}.");
            }
            else
            {
                _output.Detail($"Switched off in this configuration: {names}. Add --include-disabled to build them too.");
            }
        }

        foreach (var leftOut in solution.LeftOut)
        {
            var text = $"{leftOut.Project.Name} {leftOut.Reason}.";
            if (leftOut.WasWanted)
            {
                _output.Detail($"Warning, left out: {text}", Styles.Warning);
            }
            else
            {
                _output.Detail($"Note: {text}");
            }
        }

        if (solution.LeftOut.Any(leftOut => leftOut.WasWanted))
        {
            _output.Detail("If a missing project is in a git submodule, run 'git submodule update --init --recursive' in your project.");
            _output.Detail("If it is next to the project folder, give the folder that contains both, and add --solution.");
        }

        if (solution.Projects.Count == 0)
        {
            throw new InvalidDataException("The solution has no project to build in this configuration.");
        }
    }

    /// <summary>Old results could otherwise hide that a new one is missing. Gives the files that this build makes.</summary>
    private List<string> ClearOldOutput(FilteredSolution solution, Dictionary<string, string> solutionProperties)
    {
        var inputs = new InputList();
        foreach (var project in solution.Projects.Concat(solution.Disabled)
                                                 .Concat(solution.LeftOut.Select(leftOut => leftOut.Project))
                                                 .Where(project => File.Exists(project.Path)))
        {
            inputs.Add(project.Name, project.Path, ProjectProperties(project, solutionProperties));
        }

        var outputs = new List<string>();
        var commandOutputs = new List<string>();

        foreach (var project in solution.Projects)
        {
            try
            {
                var settings = ProjectSettings.Load(project.Path, ProjectProperties(project, solutionProperties));
                outputs.AddRange(ProjectFiles.Outputs(settings));
                commandOutputs.AddRange(ProjectFiles.CommandOutputs(settings));
            }
            catch (InvalidProjectFileException error)
            {
                throw new InvalidDataException($"The project {project.Name} cannot be read: {error.Message}", error);
            }
        }

        var old = outputs;
        if (_options.Rebuild)
        {
            old = [.. outputs, .. commandOutputs];
        }

        var deleted = 0;
        var kept = OldOutput.Delete(ProjectFolder, old, inputs.FindUser, _options.IsPartOfRepo, path =>
        {
            deleted++;
            _output.LogOnly($"  Deleted {path}");
        });

        _output.Detail($"{Count(deleted, "file")} deleted");
        if (kept.Count > 0)
        {
            _output.Detail($"Not deleted ({Count(kept.Count, "file")}), because they may be more than old results:");
            ReportList(kept.Select(file => $"{file.Path} {file.Reason}").ToList());
        }

        return [.. outputs, .. commandOutputs];
    }

    private static Dictionary<string, string> ProjectProperties(SolutionProject project, Dictionary<string, string> solutionProperties)
    {
        var properties = new Dictionary<string, string>(solutionProperties);
        if (project.Configuration?.Split('|') is [string configuration, string platform])
        {
            properties["Configuration"] = configuration;
            properties["Platform"] = platform;
        }

        return properties;
    }

    private bool Build(FilteredSolution solution, Dictionary<string, string> solutionProperties)
    {
        var names = new Dictionary<string, string>();
        foreach (var project in solution.Projects)
        {
            // Two projects may have the same name in different solution folders.
            var name = project.Name;
            if (solution.Projects.Count(other => other.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) > 1)
            {
                name = $"{name} ({Path.GetRelativePath(ProjectFolder, project.Path)})";
            }

            names[project.Path] = name;
        }

        var log = new ProjectLogOptions(_started, names, Path.Combine(_workFolder, "results.txt"));
        var logOptions = Path.Combine(_workFolder, "logger.json");
        log.Save(logOptions);
        var solutionFile = Path.Combine(_workFolder, solutionProperties["SolutionFileName"]);
        File.WriteAllText(solutionFile, solution.Text, StrictUtf8);
        var exitCode = RunMSBuild(solutionFile, solution.Configuration, solutionProperties, logOptions);

        // MSBuild's word alone is not enough: every project must have reported that it was built.
        var results = log.ReadResults();
        var rows = names.Select(project => (Name: project.Value, Result: results.GetValueOrDefault(project.Key))).ToList();
        _output.Table(ResultTable.Create(rows, NamesOfLeftOut(solution)));

        if (exitCode == 0 && rows.All(row => row.Result?.Outcome == ProjectOutcome.Built))
        {
            return true;
        }

        _output.Line($"BUILD FAILED after {ElapsedTime.Format(DateTime.UtcNow - _started)}.", Styles.Bad);
        _output.Line("The files that were made so far stay in your project, as with Visual Studio.");
        return false;
    }

    private int RunMSBuild(string solutionFile, string configuration, Dictionary<string, string> solutionProperties, string logOptions)
    {
        var start = new ProcessStartInfo("dotnet") { RedirectStandardInput = true, WorkingDirectory = ProjectFolder };
        var properties = new Dictionary<string, string>(solutionProperties)
        {
            ["Configuration"]             = configuration,
            ["Platform"]                  = SolutionFilter.Platform,
            [XboxCommand.RebuildProperty] = _options.Rebuild.ToString(),
        };

        IEnumerable<string> arguments =
        [
            "msbuild",
            solutionFile,
            "-target:Build",
            "-maxCpuCount",
            "-nodeReuse:false",
            "-noLogo",
            "-noAutoResponse",
            "-noConsoleLogger",
            $"-logger:Xbox360Build.Logging.ProjectLogger,{LoggerAssembly};{logOptions}",
            // MSBuild splits a value at a comma unless it is quoted.
            .. properties.Select(property => $"-property:{property.Key}=\"{ProjectCollection.Escape(property.Value)}\""),
        ];

        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        if (_options.LogFile is not null)
        {
            start.ArgumentList.Add("-fileLogger");
            start.ArgumentList.Add($"-fileLoggerParameters:LogFile={_options.LogFile};Append;Verbosity=normal;Encoding=UTF-8");
        }

        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        process.WaitForExit();

        return process.ExitCode;
    }

    private int ReportResults(FilteredSolution solution, IEnumerable<string> outputs)
    {
        var files = outputs.Select(LinuxFile.Find)
                           .Where(File.Exists)
                           .Select(file => Path.GetRelativePath(ProjectFolder, file))
                           .Distinct()
                           .Where(path => MainExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
                           .OrderBy(path => Array.IndexOf(MainExtensions, Path.GetExtension(path).ToLowerInvariant()))
                           .ThenBy(path => path, StringComparer.Ordinal)
                           .ToList();

        if (files.Count > 0)
        {
            _output.Line("Results in your project folder:");
            ReportList(files);
        }

        var leftOut = NamesOfLeftOut(solution);
        var time = ElapsedTime.Format(DateTime.UtcNow - _started);
        if (leftOut.Count > 0)
        {
            _output.Line($"NOT COMPLETE after {time}: {string.Join(", ", leftOut)} could not be built, see step 1. The other projects were built.", Styles.Bad);
            return Failure;
        }

        _output.Line($"Build succeeded in {time}: {Count(solution.Projects.Count, "project")}.", Styles.Good);
        return 0;
    }

    private static List<string> NamesOfLeftOut(FilteredSolution solution)
    {
        return solution.LeftOut.Where(project => project.WasWanted)
                               .Select(project => project.Project.Name)
                               .ToList();
    }

    private static string Count(int count, string name)
    {
        if (count == 1)
        {
            return $"1 {name}";
        }

        return $"{count} {name}s";
    }

    /// <summary>Shows the first lines on the screen. The log file gets all.</summary>
    private void ReportList(IReadOnlyList<string> lines)
    {
        foreach (var line in lines.Take(MaximumNamedFiles))
        {
            _output.Detail($"  {line}");
        }

        if (lines.Count > MaximumNamedFiles)
        {
            _output.Detail($"  and {lines.Count - MaximumNamedFiles} more, all in the log file");
            _output.LogOnly(string.Join('\n', lines.Skip(MaximumNamedFiles).Select(line => $"    {line}")));
        }
    }
}
