using System.Text.RegularExpressions;

namespace Xbox360Build.Sharing;

/// <summary>
/// The SHA-256 checksums of all XDK files. They are in this repo, so that everybody can look for XDK files without having
/// an XDK. They tell nothing about the files, not even their names.
/// </summary>
public sealed partial class XdkChecksums
{
    private const string Introduction = "# SHA-256 checksums of the files of an XDK, to check that none of them gets into this repo or the image.";

    private readonly HashSet<string> _checksums;

    private XdkChecksums(IEnumerable<string> checksums) => _checksums = checksums.ToHashSet(StringComparer.OrdinalIgnoreCase);

    public int Count => _checksums.Count;

    /// <exception cref="InvalidDataException">The file is not a list of checksums, or has none.</exception>
    public static XdkChecksums Read(string file)
    {
        var lines = File.ReadLines(file).Where(line => !line.StartsWith('#')).ToList();
        var wrong = lines.FirstOrDefault(line => !Checksum().IsMatch(line));
        if (wrong is not null)
        {
            throw new InvalidDataException($"{file} is not a list of checksums, because it contains this line: {wrong}");
        }

        if (lines.Count == 0)
        {
            throw new InvalidDataException($"There are no checksums in {file}.");
        }

        return new XdkChecksums(lines);
    }

    /// <summary>Writes the checksums of all files in the XDK folder. A file with carriage returns also gets one without them.</summary>
    /// <returns>The number of XDK files.</returns>
    /// <exception cref="InvalidDataException">There are no files in the XDK folder.</exception>
    public static int Write(string xdkFolder, string file)
    {
        var xdkFiles = FolderFiles.Hash(FolderFiles.List(xdkFolder), xdkFolder);
        if (xdkFiles.Count == 0)
        {
            throw new InvalidDataException($"There are no XDK files in {xdkFolder}. Run the setup-xdk script first.");
        }

        var checksums = xdkFiles.SelectMany(xdkFile => new[] { xdkFile.Hashes.Exact, xdkFile.Hashes.WithoutReturns })
                                .Distinct()
                                .Order(StringComparer.Ordinal);

        File.WriteAllText(file, string.Join('\n', checksums.Prepend(Introduction)) + "\n");
        return xdkFiles.Count;
    }

    internal bool Contains(ContentHashes hashes) => _checksums.Contains(hashes.Exact) || _checksums.Contains(hashes.WithoutReturns);

    [GeneratedRegex("^[0-9A-Fa-f]{64}$")]
    private static partial Regex Checksum();
}
