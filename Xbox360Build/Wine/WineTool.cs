using System.Diagnostics;
using System.Text;

namespace Xbox360Build.Wine;

/// <summary>Runs tools from the XDK's bin\win32 folder and batch files in Wine.</summary>
public static class WineTool
{
    private const string ToolFolder = WinePath.WindowsXdk + @"\bin\win32";

    // Started from a Linux folder, a program would see Z:\src as its folder and write that into its output.
    // Values come in as variables, so that no quoting is needed.
    private const string OpenFolder = """
        @cd /d "%XBOX360_BUILD_FOLDER%"
        @if /i not "%CD%"=="%XBOX360_BUILD_FOLDER%" echo Error: cannot open the folder %XBOX360_BUILD_FOLDER%
        @if /i not "%CD%"=="%XBOX360_BUILD_FOLDER%" exit 1

        """;

    // Linux keeps only the lowest 8 bits of an exit code, so 256 would look like success.
    private const string SaveExitCode = """
        @>"%XBOX360_BUILD_EXIT_CODE%" echo %ERRORLEVEL%

        """;

    private const string ToolScript = OpenFolder + """
        @"%XBOX360_BUILD_TOOL%" %XBOX360_BUILD_ARGUMENTS%

        """ + SaveExitCode;

    // In a cmd of its own, because the batch file may end with "exit".
    private const string CommandsScript = OpenFolder + """
        @cmd /q /d /c "%XBOX360_BUILD_COMMANDS%"

        """ + SaveExitCode;

    private const string WindowsLineEnd = "\r\n";

    // A question can also be repeated on one line.
    private const int MaximumLineLength = 1024 * 1024;

    // Any code but 0, for a script that ended before it could save one.
    private const int UnknownExitCode = 1;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly TimeSpan OutputInterval = TimeSpan.FromMilliseconds(250);

    /// <summary>Runs the tool with a response file and gives its exit code. Each line it writes is reported while it runs.</summary>
    /// <param name="tool">The file name, such as CL.exe.</param>
    /// <param name="environment">Extra variables for the tool, such as INCLUDE, with Windows paths.</param>
    public static int Run(string tool,
                          string responseFile,
                          string workingDirectory,
                          IReadOnlyDictionary<string, string> environment,
                          Action<string> reportLine)
    {
        return RunWithArguments(tool, $"\"@{WinePath.ToWindows(responseFile)}\"", workingDirectory, environment, reportLine);
    }

    /// <summary>Does the same for a tool that cannot read a response file. Values with special characters must be quoted.</summary>
    public static int RunWithArguments(string tool,
                                       string arguments,
                                       string workingDirectory,
                                       IReadOnlyDictionary<string, string> environment,
                                       Action<string> reportLine)
    {
        var variables = new Dictionary<string, string>(environment)
        {
            ["XBOX360_BUILD_TOOL"]      = $@"{ToolFolder}\{tool}",
            ["XBOX360_BUILD_ARGUMENTS"] = arguments,
            ["WINEPATH"]             = ToolFolder,
        };
        return RunScript(ToolScript, commands: null, workingDirectory, variables, reportLine);
    }

    /// <summary>Runs a batch file that may use any Windows program. The project's own tool folders come before Wine's.</summary>
    /// <param name="script">The content of the batch file.</param>
    /// <param name="programFolders">Windows folders, in addition to the XDK's.</param>
    public static int RunCommands(byte[] script,
                                  string workingDirectory,
                                  IEnumerable<string> programFolders,
                                  IReadOnlyDictionary<string, string> environment,
                                  Action<string> reportLine)
    {
        var variables = new Dictionary<string, string>(environment)
        {
            ["WINEPATH"] = string.Join(';', programFolders.Append(ToolFolder).Distinct(StringComparer.OrdinalIgnoreCase)),
            // The XDK's installer sets this for all programs.
            ["XEDK"]     = WinePath.WindowsXdk,
        };
        return RunScript(CommandsScript, script, workingDirectory, variables, reportLine);
    }

    private static int RunScript(string script,
                                 byte[]? commands,
                                 string workingDirectory,
                                 Dictionary<string, string> environment,
                                 Action<string> reportLine)
    {
        // The tools start a PDB helper that stays running and keeps their output open. Reading a pipe would
        // wait for that helper, so the output goes to a file.
        var outputDirectory = Directory.CreateTempSubdirectory("xbox-tool").FullName;
        var outputFile = Path.Combine(outputDirectory, "output.txt");
        File.WriteAllText(outputFile, string.Empty);

        var scriptFile = Path.Combine(outputDirectory, "run.cmd");
        File.WriteAllText(scriptFile, script.ReplaceLineEndings(WindowsLineEnd));

        var exitCodeFile = Path.Combine(outputDirectory, "exit-code.txt");
        var commandsFile = Path.Combine(outputDirectory, "commands.cmd");

        if (commands is not null)
        {
            File.WriteAllBytes(commandsFile, commands);
        }

        var start = new ProcessStartInfo("/bin/sh") { WorkingDirectory = workingDirectory };
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("exec wine cmd /q /d /c \"$1\" </dev/null >\"$2\" 2>&1");
        start.ArgumentList.Add("sh");
        start.ArgumentList.Add(WinePath.ToWindows(scriptFile));
        start.ArgumentList.Add(outputFile);

        // Without it Wine leaves out files with letters outside ASCII in their names.
        start.Environment["LC_ALL"] = "C.UTF-8";
        start.Environment["XBOX360_BUILD_FOLDER"] = WinePath.ToWindows(workingDirectory);
        start.Environment["XBOX360_BUILD_COMMANDS"] = WinePath.ToWindows(commandsFile);
        start.Environment["XBOX360_BUILD_EXIT_CODE"] = WinePath.ToWindows(exitCodeFile);

        foreach (var (name, value) in environment)
        {
            start.Environment[name] = value;
        }

        int exitCode;
        using (var process = Process.Start(start)!)
        using (var outputStream = new FileStream(outputFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var reader = new StreamReader(outputStream, Encoding.Latin1))
        {
            var pending = new StringBuilder();
            var output = new RepeatedOutput(reportLine);

            while (!process.WaitForExit(OutputInterval))
            {
                ReportLines(reader, pending, output);
                if (output.IsStuck || pending.Length > MaximumLineLength)
                {
                    StopWritersOf(outputFile);
                    process.WaitForExit();
                    throw new InvalidDataException("A command was stopped because it repeated the same output without end. "
                                                 + "It may be asking a question that nobody can answer.");
                }
            }

            ReportLines(reader, pending, output);
            if (pending.Length > 0)
            {
                output.Add(DecodeLine(pending.ToString()));
            }

            output.Finish();

            exitCode = ReadExitCode(exitCodeFile, process.ExitCode);
        }

        Directory.Delete(outputDirectory, recursive: true);
        return exitCode;
    }

    /// <summary>
    /// Stops the programs of one command. They are not children of the process that started them, so they are
    /// found by the file they write to. Other commands may be running at the same time.
    /// </summary>
    private static void StopWritersOf(string outputFile)
    {
        foreach (var candidate in Process.GetProcesses())
        {
            using (candidate)
            {
                try
                {
                    if (File.ResolveLinkTarget($"/proc/{candidate.Id}/fd/1", returnFinalTarget: false)?.FullName == outputFile)
                    {
                        candidate.Kill();
                    }
                }
                catch (Exception error) when (error is DirectoryNotFoundException or FileNotFoundException or InvalidOperationException)
                {
                    // The process ended by itself in the meantime.
                }
            }
        }
    }

    private static int ReadExitCode(string exitCodeFile, int processExitCode)
    {
        if (File.Exists(exitCodeFile) && int.TryParse(File.ReadAllText(exitCodeFile), out var exitCode))
        {
            return exitCode;
        }

        if (processExitCode == 0)
        {
            return UnknownExitCode;
        }

        return processExitCode;
    }

    /// <summary>Reports the lines written since the last call.</summary>
    private static void ReportLines(StreamReader reader, StringBuilder pending, RepeatedOutput output)
    {
        pending.Append(reader.ReadToEnd());
        var lines = pending.ToString().Split('\n');

        // The last line may still be incomplete.
        pending.Clear().Append(lines[^1]);
        foreach (var line in lines[..^1])
        {
            output.Add(DecodeLine(line.TrimEnd('\r')));
        }
    }

    /// <summary>Reads a line as UTF-8 where it is that, as Linux programs write it. Windows programs use a code page.</summary>
    private static string DecodeLine(string latinText)
    {
        try
        {
            return StrictUtf8.GetString(Encoding.Latin1.GetBytes(latinText));
        }
        catch (DecoderFallbackException)
        {
            return latinText;
        }
    }
}
