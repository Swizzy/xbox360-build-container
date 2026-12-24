namespace Xbox360Build.Xdk;

/// <summary>Reads the XDK installer's manifest.csv: language, component, operation, root, source, destination, ...</summary>
public static class XdkManifest
{
    public const string CopyOperation = "copy";
    public const string FileOperation = "file";

    private const string JapaneseLanguage = "0411";
    private const int LanguageColumn = 0;
    private const int OperationColumn = 2;
    private const int RootColumn = 3;
    private const int SourceColumn = 4;
    private const int DestinationColumn = 5;

    public static IReadOnlyList<ManifestEntry> Parse(TextReader reader)
    {
        var entries = new List<ManifestEntry>();
        while (reader.ReadLine() is { } line)
        {
            var columns = line.Split(',');
            if (columns.Length <= SourceColumn)
            {
                continue;
            }

            string? destination = null;
            if (columns[OperationColumn] == CopyOperation && columns.Length > DestinationColumn)
            {
                destination = columns[DestinationColumn];
            }

            var entry = new ManifestEntry(columns[LanguageColumn],
                                          columns[OperationColumn],
                                          columns[RootColumn],
                                          columns[SourceColumn],
                                          destination);

            entries.Add(entry);
        }

        return entries;
    }

    public static IReadOnlyList<ManifestEntry> SelectCopies(IEnumerable<ManifestEntry> entries)
    {
        return entries.Where(entry => entry.Operation == CopyOperation && entry.Language != JapaneseLanguage)
                      .ToList();
    }
}
