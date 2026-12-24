using Microsoft.Build.Framework;
using Spectre.Console;
using Xbox360Build.Building;
using Xbox360Build.Terminal;

namespace Xbox360Build.Logging;

/// <summary>
/// Shows one line for each project, its errors, and a sign of life while nothing finishes. Everything else is only
/// in the log file. MSBuild loads this class with the path of a <see cref="ProjectLogOptions"/> file as parameter.
/// </summary>
public sealed class ProjectLogger : ILogger
{
    private const string BuildTarget = "Build";

    // The first step of a project's own work, after the projects it needs.
    private const string FirstOwnTarget = "CreateFolders";
    private const string ProjectExtension = ".vcxproj";
    private const int MaximumErrors = 20;
    private static readonly TimeSpan QuietTime = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    // As the messages of MSBuild and of the tools in Wine show the project folder.
    private static readonly string[] ContainerFolders = ["/src/", @"C:\src\", @"c:\src\"];

    private readonly Lock _lock = new();
    private readonly Dictionary<string, DateTime> _running = [];
    private readonly Dictionary<string, int> _errors = [];
    private readonly HashSet<string> _finished = [];
    private ProjectLogOptions _options = null!;
    private Timer? _timer;
    private DateTime _lastLine = DateTime.UtcNow;
    private int _warnings;

    public LoggerVerbosity Verbosity { get; set; }

    public string? Parameters { get; set; }

    public void Initialize(IEventSource eventSource)
    {
        _options = ProjectLogOptions.Load(Parameters ?? throw new LoggerException("The logger needs the path of its options."));

        eventSource.TargetStarted += (_, target) => OnTargetStarted(target);
        eventSource.TargetFinished += (_, target) => OnTargetFinished(target);
        eventSource.ProjectFinished += (_, project) => OnProjectFinished(project);
        eventSource.ErrorRaised += (_, error) => OnError(error);
        eventSource.WarningRaised += (_, _) => _warnings++;

        _timer = new Timer(_ => ReportQuiet(), state: null, CheckInterval, CheckInterval);
    }

    public void Shutdown()
    {
        _timer?.Dispose();
        if (_warnings > 0)
        {
            Write($"  Compiler and build warnings: {_warnings}, all in the log file");
        }
    }

    private void OnTargetStarted(TargetStartedEventArgs target)
    {
        if (target.TargetName == FirstOwnTarget)
        {
            lock (_lock)
            {
                _running.TryAdd(target.ProjectFile, DateTime.UtcNow);
            }
        }
    }

    private void OnTargetFinished(TargetFinishedEventArgs target)
    {
        if (target.TargetName == BuildTarget && target.Succeeded && IsProject(target.ProjectFile))
        {
            Finish(target.ProjectFile, ProjectOutcome.Built);
        }
    }

    private void OnProjectFinished(ProjectFinishedEventArgs project)
    {
        if (project.Succeeded || project.ProjectFile is null || !IsProject(project.ProjectFile))
        {
            return;
        }

        lock (_lock)
        {
            var outcome = ProjectOutcome.Blocked;
            if (_running.ContainsKey(project.ProjectFile) || _errors.ContainsKey(project.ProjectFile))
            {
                outcome = ProjectOutcome.Failed;
            }

            Finish(project.ProjectFile, outcome);
        }
    }

    private void Finish(string projectFile, ProjectOutcome outcome)
    {
        lock (_lock)
        {
            if (!_finished.Add(projectFile))
            {
                return;
            }

            TimeSpan? took = null;
            var time = string.Empty;
            if (_running.Remove(projectFile, out var started))
            {
                took = DateTime.UtcNow - started;
                time = $" ({ElapsedTime.Format(took.Value)})";
            }

            var (result, style) = outcome switch
            {
                ProjectOutcome.Built  => ($"done{time}", Styles.Good),
                ProjectOutcome.Failed => ($"FAILED{time}", Styles.Bad),
                _                     => ("NOT BUILT, because a project it needs failed", Styles.Warning),
            };

            var total = Math.Max(_options.Names.Count, _finished.Count);
            Write($"  [{Elapsed()}] {_finished.Count}/{total} {NameOf(projectFile)}: ", result, style);
            _options.WriteResult(projectFile, new ProjectResult(outcome, took));
        }
    }

    private void OnError(BuildErrorEventArgs error)
    {
        lock (_lock)
        {
            var project = error.ProjectFile ?? string.Empty;
            var count = _errors.GetValueOrDefault(project) + 1;
            _errors[project] = count;

            if (count > MaximumErrors)
            {
                if (count == MaximumErrors + 1)
                {
                    Write($"    More errors in {NameOf(project)} are in the log file.");
                }

                return;
            }

            var place = string.Empty;
            var isInFile = !string.IsNullOrEmpty(error.File)
                        && !error.File.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)
                        && error.File != project;

            if (isInFile)
            {
                place = $"{error.File}: ";
                if (error.LineNumber > 0)
                {
                    place = $"{error.File}({error.LineNumber}): ";
                }
            }

            var code = string.Empty;
            if (!string.IsNullOrEmpty(error.Code))
            {
                code = $"{error.Code}: ";
            }

            Write("    ", $"Error in {NameOf(project)}: {WithoutContainerFolder($"{place}{code}{error.Message}")}", Styles.Bad);
        }
    }

    private void ReportQuiet()
    {
        lock (_lock)
        {
            if (DateTime.UtcNow - _lastLine < QuietTime || _running.Count == 0)
            {
                return;
            }

            Write($"  [{Elapsed()}] still working on {string.Join(", ", _running.Keys.Select(NameOf))}");
        }
    }

    private void Write(string text, string styledText = "", Style? style = null)
    {
        lock (_lock)
        {
            Screen.Output.Write(text);
            Screen.Output.WriteLine(styledText, style);
            _lastLine = DateTime.UtcNow;
        }
    }

    private string Elapsed() => ElapsedTime.Format(DateTime.UtcNow - _options.Started);

    private string NameOf(string projectFile)
    {
        if (projectFile.Length == 0)
        {
            return "the solution";
        }

        return _options.Names.GetValueOrDefault(projectFile) ?? WithoutContainerFolder(projectFile);
    }

    private static string WithoutContainerFolder(string text)
    {
        return ContainerFolders.Aggregate(text, (current, folder) => current.Replace(folder, string.Empty, StringComparison.Ordinal));
    }

    private static bool IsProject(string file) => file.EndsWith(ProjectExtension, StringComparison.OrdinalIgnoreCase);
}
