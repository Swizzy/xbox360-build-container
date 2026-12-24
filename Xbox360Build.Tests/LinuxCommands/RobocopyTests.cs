using Xbox360Build.LinuxCommands;
using Xbox360Build.Wine;

namespace Xbox360Build.Tests.LinuxCommands;

public sealed class RobocopyTests : IDisposable
{
    private static readonly DateTime OldTime = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly string _directory = Directory.CreateTempSubdirectory("robocopy").FullName;
    private readonly StringWriter _output = new();

    [Fact]
    public void Run_Mirror_CopiesAndRemovesExtraFiles()
    {
        // Setup
        Write("from/a.txt");
        Write("from/Sub/b.txt");
        Write("from/.svn/c.txt");
        Directory.CreateDirectory(Path.Combine(_directory, "from/empty"));
        Write("to/old.txt");
        Write("to/oldfolder/x/old.txt");
        Tree("to").ShouldBe(["old.txt", "oldfolder", "oldfolder/x", "oldfolder/x/old.txt"]);

        // Act
        var exitCode = Robocopy.Run(["from", "to", "/NS", "/NC", "/NP", "/NFL", "/NDL", "/NJS", "/NJH", "/MIR", "/XD", ".svn"], _directory, _output);

        // Verify
        exitCode.ShouldBe(3);
        Tree("to").ShouldBe(["Sub", "Sub/b.txt", "a.txt", "empty"]);
        File.GetLastWriteTimeUtc(Path.Combine(_directory, "to/a.txt")).ShouldBe(OldTime);
        _output.ToString().ShouldBe(string.Empty);
    }

    [Fact]
    public void Run_NothingToDo_GivesZero()
    {
        // Setup
        Write("from/a.txt");
        Robocopy.Run(["from", "to", "/MIR"], _directory, _output).ShouldBe(1);

        // Act
        var exitCode = Robocopy.Run(["from", "to", "/MIR"], _directory, _output);

        // Verify
        exitCode.ShouldBe(0);
    }

    [Fact]
    public void Run_IgnoresCase()
    {
        // Setup
        string ReadTarget() => File.ReadAllText(Path.Combine(_directory, "To/FOLDER/FILE.TXT"));

        Write("from/Folder/File.txt", "new text");
        Write("To/FOLDER/FILE.TXT", "old");
        Tree("To").ShouldBe(["FOLDER", "FOLDER/FILE.TXT"]);
        ReadTarget().ShouldBe("old");

        // Act
        var exitCode = Robocopy.Run(["FROM", "to", "/MIR"], _directory, _output);

        // Verify
        exitCode.ShouldBe(1);
        Tree("To").ShouldBe(["FOLDER", "FOLDER/FILE.TXT"]);
        ReadTarget().ShouldBe("new text");
    }

    [Fact]
    public void Run_WithoutPurge_KeepsAndReportsExtraFiles()
    {
        // Setup
        Write("from/a.txt");
        Write("to/b.txt");
        Tree("to").ShouldBe(["b.txt"]);

        // Act
        var exitCode = Robocopy.Run(["from", "to"], _directory, _output);

        // Verify
        exitCode.ShouldBe(3);
        Tree("to").ShouldBe(["a.txt", "b.txt"]);
    }

    [Fact]
    public void Run_WithoutSubfolderOption_CopiesOnlyMatchingFilesOfTheFolder()
    {
        // Setup
        Write("from/a.txt");
        Write("from/b.dat");
        Write("from/sub/c.txt");

        // Act
        var exitCode = Robocopy.Run(["from", "to", "*.txt"], _directory, _output);

        // Verify
        exitCode.ShouldBe(1);
        Tree("to").ShouldBe(["a.txt"]);
    }

    [Fact]
    public void Run_SubfoldersWithoutEmptyOnes()
    {
        // Setup
        Write("from/sub/c.txt");
        Write("from/other/d.txt");
        Directory.CreateDirectory(Path.Combine(_directory, "from/empty"));

        // Act
        var exitCode = Robocopy.Run(["from", "to", "/s", "/xf", "d.*"], _directory, _output);

        // Verify
        exitCode.ShouldBe(1);
        Tree("to").ShouldBe(["other", "sub", "sub/c.txt"]);
    }

    [Fact]
    public void Run_ExcludedFolderInTheTarget_IsKept()
    {
        // Setup
        Write("from/a.txt");
        Write("to/.svn/x");
        Tree("to").ShouldBe([".svn", ".svn/x"]);

        // Act
        var exitCode = Robocopy.Run(["from", "to", "/MIR", "/XD", ".svn"], _directory, _output);

        // Verify
        exitCode.ShouldBe(1);
        Tree("to").ShouldBe([".svn", ".svn/x", "a.txt"]);
    }

    [Fact]
    public void Run_MissingSource_IsAnError()
    {
        // Setup
        Directory.Exists(Path.Combine(_directory, "to")).ShouldBeFalse();

        // Act
        var exitCode = Robocopy.Run(["nosuch", "to", "/MIR", "/NJH", "/NJS"], _directory, _output);

        // Verify
        exitCode.ShouldBe(16);
        _output.ToString().ShouldBe("Error: robocopy stand-in: cannot find the source folder nosuch.\n");
        Directory.Exists(Path.Combine(_directory, "to")).ShouldBeFalse();
    }

    [Fact]
    public void Run_UnknownOption_IsNamed()
    {
        // Setup
        Write("from/a.txt");
        Directory.Exists(Path.Combine(_directory, "to")).ShouldBeFalse();

        // Act
        var exitCode = Robocopy.Run(["from", "to", "/MOVE"], _directory, _output);

        // Verify
        exitCode.ShouldBe(16);
        _output.ToString().ShouldBe("Error: robocopy stand-in: the option /MOVE is not supported.\n");
        Directory.Exists(Path.Combine(_directory, "to")).ShouldBeFalse();
    }

    [Fact]
    public void Run_FolderInTheWayOfAFile_GivesFour()
    {
        // Setup
        Write("from/a.txt");
        Write("from/b.txt");
        Directory.CreateDirectory(Path.Combine(_directory, "to/a.txt"));
        var source = WinePath.ToWindows(Path.Combine(_directory, "from"));

        // Act
        // 1 for the copied file, 4 for the folder in the way of a file.
        var exitCode = Robocopy.Run(["from", "to", "/NJH"], _directory, _output);

        // Verify
        exitCode.ShouldBe(5);
        _output.ToString().ShouldBe($"Error: a folder is in the way of the file: {source}\\a.txt\nCopied: {source}\\b.txt\n");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }

    private void Write(string path, string text = "x")
    {
        var file = Path.Combine(_directory, path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
        File.SetLastWriteTimeUtc(file, OldTime);
    }

    private string[] Tree(string folder)
    {
        var root = Path.Combine(_directory, folder);
        return Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories)
                        .Select(path => Path.GetRelativePath(root, path))
                        .Order(StringComparer.Ordinal)
                        .ToArray();
    }
}
