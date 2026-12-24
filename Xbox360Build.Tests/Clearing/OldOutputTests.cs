using System.Diagnostics;
using Xbox360Build.Clearing;

namespace Xbox360Build.Tests.Clearing;

/// <summary>One test for each kind of file that must never be deleted from the user's folder.</summary>
public sealed class OldOutputTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("old-output").FullName;
    private readonly string _project;
    private readonly List<string> _deleted = [];

    public OldOutputTests()
    {
        _project = Path.Combine(_root, "Test projekt å");
        Directory.CreateDirectory(_project);
    }

    [Fact]
    public void Delete_OldOutput_IsDeletedAndItsNeighborsStay()
    {
        // Setup
        Write("Release/källa.obj");
        Write("Release/other.obj");

        Exists("Release/källa.obj").ShouldBeTrue();
        Exists("Release/other.obj").ShouldBeTrue();
        Exists("Release/missing.obj").ShouldBeFalse();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("Release/källa.obj"), FullPath("Release/missing.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBeEmpty();
        _deleted.ShouldBe(["Release/källa.obj"]);
        Exists("Release/källa.obj").ShouldBeFalse();
        Exists("Release/other.obj").ShouldBeTrue();
    }

    [Fact]
    public void Delete_NameInOtherCase_IsFound()
    {
        // Setup
        Write("Release/App.obj");
        Exists("Release/App.obj").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("release/APP.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBeEmpty();
        _deleted.ShouldBe(["Release/App.obj"]);
        Exists("Release/App.obj").ShouldBeFalse();
    }

    [Fact]
    public void Delete_InputOfAnyProject_IsKeptAndNamed()
    {
        // Setup
        Write("bin/Tool.lib");
        Exists("bin/Tool.lib").ShouldBeTrue();

        var users = new Dictionary<string, string> { [FullPath("bin/Tool.lib")] = "Plugin" };

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("bin/Tool.lib")],
                                    findUser: path => users.GetValueOrDefault(path),
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("bin/Tool.lib", "is a source or input of the project Plugin")]);
        _deleted.ShouldBeEmpty();
        Exists("bin/Tool.lib").ShouldBeTrue();
    }

    [Fact]
    public void Delete_FileOutsideTheProjectFolder_IsKeptAndNamed()
    {
        // Setup
        // The other folder's name starts with the project folder's name.
        Write("../Test projekt å 2/x.obj");
        Exists("../Test projekt å 2/x.obj").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("../Test projekt å 2/x.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("../Test projekt å 2/x.obj", "is outside the project folder")]);
        _deleted.ShouldBeEmpty();
        Exists("../Test projekt å 2/x.obj").ShouldBeTrue();
    }

    [Fact]
    public void Delete_FileBehindALinkedFolder_IsKeptAndNamed()
    {
        // Setup
        Write("real/x.obj");
        Directory.CreateSymbolicLink(FullPath("Release"), "real");
        Exists("Release/x.obj").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("Release/x.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("Release/x.obj", "is reached through the link Release")]);
        _deleted.ShouldBeEmpty();
        Exists("Release/x.obj").ShouldBeTrue();
    }

    [Fact]
    public void Delete_LinkItself_IsKeptAndNamed()
    {
        // Setup
        Write("real.obj");
        File.CreateSymbolicLink(FullPath("x.obj"), "real.obj");
        File.CreateSymbolicLink(FullPath("broken.obj"), "/nowhere/x.obj");

        Exists("real.obj").ShouldBeTrue();
        IsLink("x.obj").ShouldBeTrue();
        IsLink("broken.obj").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("x.obj"), FullPath("broken.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        KeptFile[] expected =
        [
            new("x.obj", "is reached through the link x.obj"),
            new("broken.obj", "is reached through the link broken.obj"),
        ];

        kept.ShouldBe(expected);
        _deleted.ShouldBeEmpty();
        Exists("real.obj").ShouldBeTrue();
        IsLink("x.obj").ShouldBeTrue();
        IsLink("broken.obj").ShouldBeTrue();
    }

    [Fact]
    public void Delete_Folder_IsKeptAndNamed()
    {
        // Setup
        Directory.CreateDirectory(FullPath("Release"));
        Directory.Exists(FullPath("Release")).ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("Release")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("Release", "is a folder")]);
        _deleted.ShouldBeEmpty();
        Directory.Exists(FullPath("Release")).ShouldBeTrue();
    }

    [Theory]
    [InlineData(".git/x.obj")]
    [InlineData("Sub/.GIT/x.obj")]
    [InlineData("Sub/.git")]
    public void Delete_GitsOwnData_IsKeptAndNamed(string path)
    {
        // Setup
        Write(path);
        Exists(path).ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath(path)],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile(path, "belongs to git's own data")]);
        _deleted.ShouldBeEmpty();
        Exists(path).ShouldBeTrue();
    }

    [Fact]
    public void Delete_FileThatGitTracks_IsKeptAndNamed()
    {
        // Setup
        Write("bin/färdig.lib");
        Write("bin/new.lib");
        Commit(string.Empty, "bin/färdig.lib");

        Exists("bin/färdig.lib").ShouldBeTrue();
        Exists("bin/new.lib").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("bin/Färdig.lib"), FullPath("bin/new.lib")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("bin/färdig.lib", "is a file that git tracks")]);
        _deleted.ShouldBe(["bin/new.lib"]);
        Exists("bin/färdig.lib").ShouldBeTrue();
        Exists("bin/new.lib").ShouldBeFalse();
    }

    [Fact]
    public void Delete_FileThatARepoInsideTheProjectTracks_IsKept()
    {
        // Setup
        Write("a.obj");
        Write("Sub/bin/x.lib");
        Commit("Sub", "bin/x.lib");
        Commit(string.Empty, "a.obj");
        Exists("Sub/bin/x.lib").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("Sub/bin/x.lib")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("Sub/bin/x.lib", "is a file that git tracks")]);
        _deleted.ShouldBeEmpty();
        Exists("Sub/bin/x.lib").ShouldBeTrue();
    }

    [Fact]
    public void Delete_GitDataCannotBeRead_KeepsTheFileAndSaysWhy()
    {
        // Setup
        Write("a.obj");
        Commit(string.Empty, "a.obj");
        Write("Sub/x.obj");
        File.WriteAllText(FullPath("Sub/.git"), "gitdir: C:/repos/other/.git/modules/Sub");
        Exists("Sub/x.obj").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("Sub/x.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("Sub/x.obj", "is in a git repository that cannot be read here, so git cannot tell if it tracks the file")]);
        _deleted.ShouldBeEmpty();
        Exists("Sub/x.obj").ShouldBeTrue();
    }

    [Fact]
    public void Delete_ProjectIsPartOfALargerRepo_KeepsWhatThatRepoMayTrack()
    {
        // Setup
        Write("x.obj");
        Write("Sub/new.obj");
        Write("Sub/a.txt");
        Commit("Sub", "a.txt");

        Exists("x.obj").ShouldBeTrue();
        Exists("Sub/new.obj").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("x.obj"), FullPath("Sub/new.obj")],
                                    findUser: _ => null,
                                    isPartOfRepo: true,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("x.obj", "may be tracked by the larger git repository around the project folder")]);
        _deleted.ShouldBe(["Sub/new.obj"]);
        Exists("x.obj").ShouldBeTrue();
        Exists("Sub/new.obj").ShouldBeFalse();
    }

    [Fact]
    public void Delete_ReadOnlyFile_IsKeptAndNamed()
    {
        // Setup
        Write("x.lib");
        File.SetUnixFileMode(FullPath("x.lib"), UnixFileMode.UserRead);
        Exists("x.lib").ShouldBeTrue();

        // Act
        var kept = OldOutput.Delete(_project,
                                    [FullPath("x.lib")],
                                    findUser: _ => null,
                                    isPartOfRepo: false,
                                    _deleted.Add);

        // Verify
        kept.ShouldBe([new KeptFile("x.lib", "is read-only or open in another program")]);
        _deleted.ShouldBeEmpty();
        Exists("x.lib").ShouldBeTrue();
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_root, recursive: true);
    }

    private void Commit(string folder, string file)
    {
        foreach (var arguments in new string[][] { ["init", "--quiet"], ["add", "--force", file] })
        {
            using var process = Process.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = FullPath(folder) })!;
            process.WaitForExit();
            process.ExitCode.ShouldBe(0);
        }
    }

    private string FullPath(string path) => Path.GetFullPath(path, _project);

    private bool Exists(string path) => File.Exists(FullPath(path));

    private bool IsLink(string path) => new FileInfo(FullPath(path)).LinkTarget is not null;

    private void Write(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FullPath(path))!);
        File.WriteAllText(FullPath(path), "content");
    }
}
