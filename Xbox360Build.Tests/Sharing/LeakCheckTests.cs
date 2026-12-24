using System.Diagnostics;
using System.Text;
using Xbox360Build.Sharing;

namespace Xbox360Build.Tests.Sharing;

/// <summary>Uses a small folder in place of an XDK and a new git repo.</summary>
public sealed class LeakCheckTests : IDisposable
{
    private const string HeaderText = "// header\r\nint answer;\r\n";
    private readonly string _root = Directory.CreateTempSubdirectory("leak-tests").FullName;
    private readonly string _xdk;
    private readonly string _repo;
    private readonly string _checksums;

    public LeakCheckTests()
    {
        _xdk = Path.Combine(_root, "xdk");
        _repo = Path.Combine(_root, "repo");
        _checksums = Path.Combine(_root, "checksums.txt");

        Write(_xdk, "include/answer.h", HeaderText);
        Write(_xdk, "bin/tool.exe", "tool\0binary");
        Write(_xdk, "empty.txt", string.Empty);
        XdkChecksums.Write(_xdk, _checksums);

        Write(_repo, "own.txt", "own text");
        Write(_repo, "empty.txt", string.Empty);

        Git("init", "--quiet");
        Commit();
    }

    [Fact]
    public void CheckRepo_OwnAndEmptyFiles_FindsNothing()
    {
        // Act
        var result = LeakCheck.CheckRepo(_checksums, _repo);

        // Verify
        result.Matches.ShouldBeEmpty();
        result.Checksums.ShouldBe(3);
        result.Files.ShouldBe(1);
        result.HistoryFiles.ShouldBe(1);
    }

    [Fact]
    public void CheckRepo_CopiedFile_IsFoundInFolderAndHistory()
    {
        // Setup
        Write(_repo, "Mapp å/renamed.bin", "tool\0binary");
        Commit();

        // Act
        var matches = LeakCheck.CheckRepo(_checksums, _repo).Matches;

        // Verify
        LeakMatch[] expected =
        [
            new("Mapp å/renamed.bin", InHistory: false),
            new("Mapp å/renamed.bin", InHistory: true),
        ];

        matches.ShouldBe(expected);
    }

    [Fact]
    public void CheckRepo_FileNotCommittedYet_IsFound()
    {
        // Setup
        Write(_repo, "new.bin", "tool\0binary");

        // Act
        var match = LeakCheck.CheckRepo(_checksums, _repo).Matches.ShouldHaveSingleItem();

        // Verify
        match.ShouldBe(new LeakMatch("new.bin", InHistory: false));
    }

    [Fact]
    public void CheckRepo_DeletedFileOnAnotherBranch_IsFoundInHistory()
    {
        // Setup
        Git("checkout", "--quiet", "-b", "other");
        Write(_repo, "tool.exe", "tool\0binary");
        Commit();
        File.Delete(Path.Combine(_repo, "tool.exe"));
        Commit();
        Git("checkout", "--quiet", "-");

        // Act
        var match = LeakCheck.CheckRepo(_checksums, _repo).Matches.ShouldHaveSingleItem();

        // Verify
        match.ShouldBe(new LeakMatch("tool.exe", InHistory: true));
    }

    [Fact]
    public void CheckRepo_OtherLineEnds_AreFound()
    {
        // Setup
        Write(_repo, "answer.h", HeaderText.Replace("\r", string.Empty));

        // Act
        var match = LeakCheck.CheckRepo(_checksums, _repo).Matches.ShouldHaveSingleItem();

        // Verify
        match.ShouldBe(new LeakMatch("answer.h", InHistory: false));
    }

    [Fact]
    public void CheckFolder_CopiedAndOtherFiles_FindsTheCopies()
    {
        // Setup
        Write(_root, "image/usr/own.txt", "own text");
        Write(_root, "image/usr/.hidden/tool", "tool\0binary");
        Directory.CreateSymbolicLink(Path.Combine(_root, "image/link"), "usr");

        // Opening a pipe that nobody writes to would never end.
        using var makePipe = Process.Start("mkfifo", [Path.Combine(_root, "image/pipe")]);
        makePipe.WaitForExit();
        makePipe.ExitCode.ShouldBe(0);

        // Act
        var result = LeakCheck.CheckFolder(_checksums, Path.Combine(_root, "image"));

        // Verify
        result.Matches.ShouldBe([new LeakMatch("usr/.hidden/tool", InHistory: false)]);
        result.Files.ShouldBe(2);
    }

    [Fact]
    public void CheckRepo_NotARepo_Throws()
    {
        // Act
        var error = Should.Throw<InvalidDataException>(() => LeakCheck.CheckRepo(_checksums, _xdk));

        // Verify
        error.Message.ShouldBe($"git rev-parse failed in {_xdk}. Its message is above.");
    }

    [Fact]
    public void CheckRepo_ShallowClone_Throws()
    {
        // Setup
        Write(_repo, "second.txt", "second");
        Commit();
        var clone = Path.Combine(_root, "clone");
        Git("clone", "--quiet", "--depth", "1", $"file://{_repo}", clone);

        // Act
        var error = Should.Throw<InvalidDataException>(() => LeakCheck.CheckRepo(_checksums, clone));

        // Verify
        error.Message.ShouldBe($"{clone} is a shallow clone, so most of its history cannot be checked. Run \"git fetch --unshallow\" first.");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_root, recursive: true);
    }

    private static void Write(string folder, string name, string text)
    {
        var file = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private void Commit()
    {
        Git("add", "--all");
        Git("-c", "user.name=Test", "-c", "user.email=test@example.com", "commit", "--quiet", "--message", "test");
    }

    private void Git(params string[] arguments)
    {
        using var process = Process.Start(new ProcessStartInfo("git", arguments) { WorkingDirectory = _repo })!;
        process.WaitForExit();
        process.ExitCode.ShouldBe(0);
    }
}
