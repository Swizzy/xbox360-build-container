using Xbox360Build.Wine;

namespace Xbox360Build.Tests.Wine;

public sealed class LinuxFileTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("linux-file").FullName;

    [Fact]
    public void Find_IgnoresCaseButPrefersTheExactName()
    {
        // Setup
        Directory.CreateDirectory(Path.Combine(_directory, "Sub"));
        File.WriteAllText(Path.Combine(_directory, "Sub", "File.txt"), string.Empty);
        File.WriteAllText(Path.Combine(_directory, "Sub", "file.txt"), string.Empty);

        // Act and verify
        LinuxFile.Find(Path.Combine(_directory, "sub", "file.txt")).ShouldBe(Path.Combine(_directory, "Sub", "file.txt"));
        LinuxFile.Find(Path.Combine(_directory, "SUB", "File.txt")).ShouldBe(Path.Combine(_directory, "Sub", "File.txt"));
    }

    [Fact]
    public void Find_KeepsTheRestOfAMissingPath()
    {
        // Setup
        Directory.CreateDirectory(Path.Combine(_directory, "Sub"));

        // Act and verify
        LinuxFile.Find(Path.Combine(_directory, "sub", "New", "x")).ShouldBe(Path.Combine(_directory, "Sub", "New", "x"));
    }

    [Fact]
    public void FindSpelling_GivesTheNamesOnDisk()
    {
        // Setup
        Directory.CreateDirectory(Path.Combine(_directory, "Sub"));
        File.WriteAllText(Path.Combine(_directory, "Sub", "File.txt"), string.Empty);

        // Act and verify
        LinuxFile.FindSpelling(_directory, "SUB/../sub/FILE.txt").ShouldBe("Sub/File.txt");
        LinuxFile.FindSpelling(_directory, "Sub/gone.txt").ShouldBeNull();
        LinuxFile.FindSpelling(_directory, "Sub").ShouldBeNull();
        LinuxFile.FindSpelling(Path.Combine(_directory, "Sub"), "../other.txt").ShouldBeNull();
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }
}
