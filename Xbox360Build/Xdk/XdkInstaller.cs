using System.Diagnostics;
using Spectre.Console;
using Xbox360Build.Terminal;

namespace Xbox360Build.Xdk;

/// <summary>
/// Sets up an XDK from its installer without running it: the installer is a set of cabinet files, and its
/// manifest.csv lists the copies its setup program would make.
/// </summary>
public static class XdkInstaller
{
    public const string CompleteMarker = ".complete";

    private const string ManifestFile = "manifest.csv";
    private const int TotalSteps = 4;
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromSeconds(5);

    private static readonly string[] UnpackFilters =
    [
        ManifestFile,
        "XDK/bin/*",
        "XDK/include/*",
        "XDK/lib/*",
        "XDK/TechPreview/Jul12Compiler/*",
        "PROGRAMFILES/MSBuild/*",
    ];

    // The parts of the XDK a build uses; copies to anywhere else (samples, documentation) are left out.
    private static readonly string[] CopyDestinations = [@"XDK\bin\", @"XDK\include\", @"XDK\lib\"];

    private static readonly string[] UnpackedFolders = [.. CopyDestinations, @"XDK\TechPreview\Jul12Compiler\"];

    public static void Install(string installerPath, string xdkDirectory)
    {
        var elapsed = Stopwatch.StartNew();
        var marker = Path.Combine(xdkDirectory, CompleteMarker);
        if (File.Exists(marker))
        {
            Screen.Output.WriteLine("The XDK is already set up; nothing to do.");
            return;
        }

        Report(step: 1, elapsed, "Checking that the XDK folder is empty ...");
        Directory.CreateDirectory(xdkDirectory);

        var existing = Directory.EnumerateFileSystemEntries(xdkDirectory).FirstOrDefault();
        if (existing is not null)
        {
            throw new XdkFolderNotEmptyException(xdkDirectory, Path.GetFileName(existing));
        }

        // The only folder this setup ever deletes: it was created by this run, in a folder that was empty.
        var unpacked = Path.Combine(xdkDirectory, "unpacked");
        Directory.CreateDirectory(unpacked);

        Report(step: 2, elapsed, "Unpacking the installer (a minute or two) ...");
        var exitCode = Unpack(installerPath, unpacked, elapsed);

        var manifestPath = Path.Combine(unpacked, ManifestFile);
        if (!File.Exists(manifestPath))
        {
            Directory.Delete(unpacked, recursive: true);
            throw new InvalidXdkInstallerException(installerPath);
        }

        if (exitCode != 0)
        {
            Directory.Delete(unpacked, recursive: true);
            throw new InvalidDataException($"The XDK installer is damaged: cabextract ended with exit code {exitCode}.");
        }

        Report(step: 3, elapsed, "Copying files as the installer's manifest says ...");

        IReadOnlyList<ManifestEntry> entries;
        using (var reader = new StreamReader(manifestPath, System.Text.Encoding.Latin1))
        {
            entries = XdkManifest.Parse(reader);
        }

        var unpackedFiles = entries.Where(entry => entry.Operation == XdkManifest.FileOperation && IsIn(UnpackedFolders, entry.Source));
        var missing = ManifestCopier.FindMissing(unpacked, unpackedFiles);
        if (missing.Count > 0)
        {
            Directory.Delete(unpacked, recursive: true);
            throw new InvalidDataException($"The XDK installer is damaged or incomplete: {missing.Count} files are missing, such as {missing[0].Source}.");
        }

        var copies = XdkManifest.SelectCopies(entries)
                                .Where(copy => IsIn(CopyDestinations, copy.Destination!))
                                .ToList();

        ManifestCopier.Apply(unpacked, copies);
        Screen.Output.WriteLine($"      copied {copies.Count} files");

        Report(step: 4, elapsed, "Moving everything into place ...");
        Directory.Move(Path.Combine(unpacked, "XDK"), Path.Combine(xdkDirectory, "sdk"));

        var buildFiles = Path.Combine(unpacked, "PROGRAMFILES", "MSBuild");
        var platforms = Directory.EnumerateDirectories(buildFiles, "Platforms", SearchOption.AllDirectories).Single();

        Directory.CreateDirectory(Path.Combine(xdkDirectory, "msbuild"));
        Directory.Move(platforms, Path.Combine(xdkDirectory, "msbuild", "Platforms"));
        Directory.Delete(unpacked, recursive: true);

        File.WriteAllText(marker, string.Empty);
        Screen.Output.WriteLine($"Done in {elapsed.Elapsed:mm\\:ss}. The XDK is ready.", Styles.Good);
    }

    private static bool IsIn(string[] folders, string path)
    {
        return folders.Any(folder => path.StartsWith(folder, StringComparison.OrdinalIgnoreCase));
    }

    private static int Unpack(string installerPath, string directory, Stopwatch elapsed)
    {
        // --no-overwrite keeps the first of two files with the same name: English comes before Japanese.
        var start = new ProcessStartInfo("cabextract") { RedirectStandardOutput = true };
        start.ArgumentList.Add("--no-overwrite");
        start.ArgumentList.Add("--directory");
        start.ArgumentList.Add(directory);

        foreach (var filter in UnpackFilters)
        {
            start.ArgumentList.Add("--filter");
            start.ArgumentList.Add(filter);
        }

        start.ArgumentList.Add(installerPath);

        using var process = Process.Start(start)!;
        var files = 0;
        var nextReport = elapsed.Elapsed + ProgressInterval;

        while (process.StandardOutput.ReadLine() is not null)
        {
            files++;
            if (elapsed.Elapsed >= nextReport)
            {
                Screen.Output.WriteLine($"      {elapsed.Elapsed:mm\\:ss}  {files} files so far");
                nextReport = elapsed.Elapsed + ProgressInterval;
            }
        }

        process.WaitForExit();
        Screen.Output.WriteLine($"      unpacked about {files} files");

        return process.ExitCode;
    }

    private static void Report(int step, Stopwatch elapsed, string message)
    {
        Screen.Output.WriteLine($"Step {step}/{TotalSteps} [{elapsed.Elapsed:mm\\:ss}]: {message}", Styles.Step);
    }
}
