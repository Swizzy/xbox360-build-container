using System.IO.Enumeration;

namespace Xbox360Build.LinuxCommands;

/// <summary>The part of robocopy's options that build commands use.</summary>
public sealed record RobocopyOptions(string Source, string Target)
{
    private static readonly string[] IgnoredOptions = ["/NS", "/NC", "/NP", "/NDL", "/NJS", "/NJH", "/R:", "/W:", "/MT"];

    public IReadOnlyList<string> Files { get; private init; } = [];

    public IReadOnlyList<string> ExcludedFiles { get; private init; } = [];

    public IReadOnlyList<string> ExcludedFolders { get; private init; } = [];

    public bool Subfolders { get; private init; }

    public bool EmptyFolders { get; private init; }

    public bool Purge { get; private init; }

    public bool ListFiles { get; private init; } = true;

    /// <exception cref="ArgumentException">An option is not supported, or a folder is missing.</exception>
    public static RobocopyOptions Parse(IReadOnlyList<string> arguments)
    {
        var names = new List<string>();
        var excludedFiles = new List<string>();
        var excludedFolders = new List<string>();

        var current = names;

        var subfolders = false;
        var emptyFolders = false;
        var purge = false;
        var listFiles = true;

        foreach (var argument in arguments)
        {
            if (!argument.StartsWith('/'))
            {
                current.Add(argument);
                continue;
            }

            var option = argument.ToUpperInvariant();
            current = names;

            switch (option)
            {
                case "/S":
                    subfolders = true;
                    break;

                case "/E":
                    subfolders = true;
                    emptyFolders = true;
                    break;

                case "/PURGE":
                    purge = true;
                    break;

                case "/MIR":
                    subfolders = true;
                    emptyFolders = true;
                    purge = true;
                    break;

                case "/XF":
                    current = excludedFiles;
                    break;

                case "/XD":
                    current = excludedFolders;
                    break;

                case "/NFL":
                    listFiles = false;
                    break;

                default:
                    if (!IgnoredOptions.Any(ignored => option == ignored || (option.StartsWith(ignored, StringComparison.Ordinal) && option.Contains(':'))))
                    {
                        throw new ArgumentException($"the option {argument} is not supported");
                    }

                    break;
            }
        }

        if (names.Count < 2)
        {
            throw new ArgumentException("it needs a source folder and a target folder");
        }

        return new RobocopyOptions(names[0], names[1])
        {
            Files           = names[2..],
            ExcludedFiles   = excludedFiles,
            ExcludedFolders = excludedFolders,
            Subfolders      = subfolders,
            EmptyFolders    = emptyFolders,
            Purge           = purge,
            ListFiles       = listFiles,
        };
    }

    public bool IncludesFile(string name)
    {
        return (Files.Count == 0 || Matches(Files, name)) && !Matches(ExcludedFiles, name);
    }

    public bool IncludesFolder(string name) => !Matches(ExcludedFolders, name);

    private static bool Matches(IReadOnlyList<string> patterns, string name)
    {
        return patterns.Any(pattern => FileSystemName.MatchesWin32Expression(FileSystemName.TranslateWin32Expression(pattern), name));
    }
}
