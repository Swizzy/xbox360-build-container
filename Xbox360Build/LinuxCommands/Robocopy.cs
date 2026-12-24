using Xbox360Build.Wine;

namespace Xbox360Build.LinuxCommands;

/// <summary>Copies folders like Windows' robocopy, which Wine has no working version of.</summary>
public sealed class Robocopy
{
    public const string Name = "robocopy";

    // robocopy's exit code is the sum of these. 0 to 7 mean success.
    private const int Copied = 1;
    private const int Extra = 2;
    private const int Mismatched = 4;
    private const int Failed = 8;
    private const int NothingDone = 16;

    private readonly RobocopyOptions _options;
    private readonly TextWriter _output;
    private int _result;

    private Robocopy(RobocopyOptions options, TextWriter output)
    {
        _options = options;
        _output = output;
    }

    public static int Run(IReadOnlyList<string> arguments, string directory, TextWriter output)
    {
        RobocopyOptions options;
        try
        {
            options = RobocopyOptions.Parse(arguments);
        }
        catch (ArgumentException error)
        {
            output.WriteLine($"Error: robocopy stand-in: {error.Message}.");
            return NothingDone;
        }

        // An excluded folder can also be given as a full path. Only names are compared, so that must not go unnoticed.
        var excludedPath = options.ExcludedFolders.Concat(options.ExcludedFiles).FirstOrDefault(name => name.AsSpan().ContainsAny('\\', '/'));
        if (excludedPath is not null)
        {
            output.WriteLine($"Error: robocopy stand-in: excluding the path {excludedPath} is not supported, only a name.");
            return NothingDone;
        }

        var source = LinuxFile.Find(Path.GetFullPath(WinePath.ToLinux(options.Source), directory));
        var target = LinuxFile.Find(Path.GetFullPath(WinePath.ToLinux(options.Target), directory));
        if (!Directory.Exists(source))
        {
            output.WriteLine($"Error: robocopy stand-in: cannot find the source folder {options.Source}.");
            return NothingDone;
        }

        var copy = new Robocopy(options, output);
        copy.CopyFolder(source, target);

        return copy._result;
    }

    private void CopyFolder(string source, string target)
    {
        Try(target, () => Directory.CreateDirectory(target));
        if (!Directory.Exists(target))
        {
            return;
        }

        var targetFiles = Names(Directory.EnumerateFiles(target));
        var targetFolders = Names(Directory.EnumerateDirectories(target));

        foreach (var file in Directory.EnumerateFiles(source).Order(StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            var existed = targetFiles.Remove(name, out var existing);
            if (targetFolders.Remove(name))
            {
                Report(Mismatched, "Error: a folder is in the way of the file", file, isError: true);
            }
            else if (_options.IncludesFile(name))
            {
                CopyFile(file, existing ?? Path.Combine(target, name), existed);
            }
        }

        if (_options.Subfolders)
        {
            foreach (var folder in Directory.EnumerateDirectories(source).Order(StringComparer.Ordinal))
            {
                var name = Path.GetFileName(folder);
                targetFolders.Remove(name, out var existing);
                if (targetFiles.Remove(name))
                {
                    Report(Mismatched, "Error: a file is in the way of the folder", folder, isError: true);
                }
                else if (_options.IncludesFolder(name) && (_options.EmptyFolders || Directory.EnumerateFileSystemEntries(folder).Any()))
                {
                    CopyFolder(folder, existing ?? Path.Combine(target, name));
                }
            }

            foreach (var (name, folder) in targetFolders.Where(folder => _options.IncludesFolder(folder.Key)))
            {
                RemoveExtra(folder, () => Directory.Delete(folder, recursive: true));
            }
        }

        foreach (var (name, file) in targetFiles.Where(file => _options.IncludesFile(file.Key)))
        {
            RemoveExtra(file, () => File.Delete(file));
        }
    }

    private void CopyFile(string source, string target, bool existed)
    {
        var from = new FileInfo(source);
        var to = new FileInfo(target);
        if (existed && from.Length == to.Length && from.LastWriteTimeUtc == to.LastWriteTimeUtc)
        {
            return;
        }

        Try(source, () =>
        {
            File.Copy(source, target, overwrite: true);
            File.SetLastWriteTimeUtc(target, from.LastWriteTimeUtc);
            Report(Copied, "Copied", source, isError: false);
        });
    }

    private void RemoveExtra(string path, Action remove)
    {
        if (!_options.Purge)
        {
            Report(Extra, "Extra", path, isError: false);
            return;
        }

        Try(path, () =>
        {
            remove();
            Report(Extra, "Removed extra", path, isError: false);
        });
    }

    private void Try(string path, Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Report(Failed, $"Error: {error.Message}", path, isError: true);
        }
    }

    private void Report(int result, string text, string path, bool isError)
    {
        _result |= result;
        if (isError || _options.ListFiles)
        {
            _output.WriteLine($"{text}: {WinePath.ToWindows(path)}");
        }
    }

    private static Dictionary<string, string> Names(IEnumerable<string> paths)
    {
        // Two names that differ only in case cannot both exist in Windows. The first one is used.
        return paths.Order(StringComparer.Ordinal)
                    .GroupBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
    }
}
