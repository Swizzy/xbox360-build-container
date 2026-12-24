using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Xbox360Build.Sharing;

/// <summary>Reads the files and the history of a git repo with the git program.</summary>
internal sealed class GitRepo
{
    private const string BlobType = "blob";
    private readonly string _folder;

    private GitRepo(string folder) => _folder = folder;

    /// <exception cref="InvalidDataException">The folder is not in a git repo, or a part of the history is missing.</exception>
    public static GitRepo Open(string folder)
    {
        var repo = new GitRepo(new GitRepo(folder).Run("rev-parse", "--show-toplevel").TrimEnd('\n'));
        if (repo.Run("rev-parse", "--is-shallow-repository").Trim() != "false")
        {
            throw new InvalidDataException($"{folder} is a shallow clone, so most of its history cannot be checked. Run \"git fetch --unshallow\" first.");
        }

        return repo;
    }

    /// <summary>Gives the files in the folder, relative to it, without those that git ignores.</summary>
    public IReadOnlyList<string> ListFiles()
    {
        return Run("ls-files", "-z", "--cached", "--others", "--exclude-standard").Split('\0', StringSplitOptions.RemoveEmptyEntries)
                                                                                  .Distinct()
                                                                                  .Where(name => new FileInfo(FullPath(name)) is { Exists: true, LinkTarget: null })
                                                                                  .ToList();
    }

    public string FullPath(string name) => Path.Combine(_folder, name);

    /// <summary>Gives every file content in the commits of all branches and tags, with one of its names.</summary>
    public IEnumerable<(string Name, ContentHashes Hashes)> ReadHistory()
    {
        var objects = Run("rev-list", "--objects", "--all").Split('\n', StringSplitOptions.RemoveEmptyEntries)
                                                           .Select(line => line.Split(' ', 2))
                                                           .ToList();

        using var process = Start("cat-file", "--batch");
        foreach (var entry in objects)
        {
            process.StandardInput.Write($"{entry[0]}\n");
            process.StandardInput.Flush();

            var output = process.StandardOutput.BaseStream;
            var header = ReadLine(output);
            if (header.Split(' ') is not [_, string type, string size])
            {
                throw new InvalidDataException($"git cannot read an object: {header}");
            }

            var content = new byte[int.Parse(size, CultureInfo.InvariantCulture)];
            output.ReadExactly(content);
            // A line end follows each object.
            output.ReadByte();

            if (type == BlobType && ContentHashes.Of(new MemoryStream(content)) is { } hashes)
            {
                yield return (entry.ElementAtOrDefault(1) ?? entry[0], hashes);
            }
        }

        process.StandardInput.Close();
        process.WaitForExit();
    }

    private static string ReadLine(Stream stream)
    {
        var line = new List<byte>();
        int value;

        while ((value = stream.ReadByte()) != '\n')
        {
            if (value < 0)
            {
                throw new InvalidDataException("git stopped while it read the history.");
            }

            line.Add((byte)value);
        }

        return Encoding.UTF8.GetString([.. line]);
    }

    private string Run(params string[] arguments)
    {
        using var process = Start(arguments);
        process.StandardInput.Close();
        var output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidDataException($"git {arguments[0]} failed in {_folder}. Its message is above.");
        }

        return output;
    }

    private Process Start(params string[] arguments)
    {
        return Process.Start(new ProcessStartInfo("git", arguments)
        {
            WorkingDirectory       = _folder,
            RedirectStandardInput  = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = Encoding.UTF8,
        })!;
    }
}
