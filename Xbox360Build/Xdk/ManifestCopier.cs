namespace Xbox360Build.Xdk;

/// <summary>Applies the manifest's copy rows. Names are matched without regard to case, as on Windows.</summary>
public static class ManifestCopier
{
    private static readonly EnumerationOptions IgnoreCase = new()
    {
        MatchCasing      = MatchCasing.CaseInsensitive,
        AttributesToSkip = FileAttributes.None,
    };

    public static void Apply(string rootDirectory, IEnumerable<ManifestEntry> copies)
    {
        foreach (var copy in copies)
        {
            var source = Resolve(rootDirectory, copy.Source);
            if (!File.Exists(source))
            {
                throw new FileNotFoundException($"The XDK installer's manifest copies {copy.Source}, but it was not unpacked.");
            }

            var destination = Resolve(rootDirectory, copy.Destination!);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(source, destination, overwrite: true);
        }
    }

    public static IReadOnlyList<ManifestEntry> FindMissing(string rootDirectory, IEnumerable<ManifestEntry> files)
    {
        return files.Where(file => !File.Exists(Resolve(rootDirectory, file.Source))).ToList();
    }

    private static string Resolve(string rootDirectory, string windowsPath)
    {
        var current = rootDirectory;
        foreach (var part in windowsPath.Split('\\', StringSplitOptions.RemoveEmptyEntries))
        {
            var exact = Path.Combine(current, part);
            if (!Path.Exists(exact) && Directory.Exists(current))
            {
                exact = Directory.EnumerateFileSystemEntries(current, part, IgnoreCase).FirstOrDefault(exact);
            }

            current = exact;
        }

        return current;
    }
}
