using System.Text;
using Xbox360Build.Wine;

namespace Xbox360Build.CommandLines;

/// <summary>Reads and writes the *.command.1.tlog files in which VS2010 records each tool's command lines.</summary>
public static class CommandLog
{
    private const char InputMarker = '^';
    private const char InputSeparator = '|';
    private const string LineEnd = "\r\n";

    public static string FileNameFor(string tool) => $"{tool}.command.1.tlog";

    /// <summary>Gives the name VS2010 uses for an input: its full Windows path in upper case.</summary>
    public static string InputName(string linuxFullPath) => WinePath.ToWindows(linuxFullPath).ToUpperInvariant();

    public static string JoinInputs(IEnumerable<string> inputNames)
    {
        return string.Join(InputSeparator, inputNames.Order(StringComparer.Ordinal));
    }

    public static void Write(string path, IReadOnlyList<CommandLogEntry> entries)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var text = new StringBuilder();

        foreach (var entry in entries)
        {
            text.Append(InputMarker).Append(entry.Inputs).Append(LineEnd).Append(entry.Command).Append(LineEnd);
        }

        File.WriteAllText(path, text.ToString(), Encoding.Unicode);
    }

    public static IReadOnlyList<CommandLogEntry> Read(string path)
    {
        var entries = new List<CommandLogEntry>();
        foreach (var line in File.ReadLines(path, Encoding.Unicode))
        {
            if (line.StartsWith(InputMarker))
            {
                entries.Add(new CommandLogEntry(line[1..], string.Empty));
            }
            else if (entries.Count == 0)
            {
                throw new InvalidDataException($"Not a command log: {path}");
            }
            else
            {
                // A long command continues on the next lines.
                var last = entries[^1];
                entries[^1] = last with { Command = $"{last.Command}\n{line}".TrimStart('\n') };
            }
        }

        return entries;
    }
}
