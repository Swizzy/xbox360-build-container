using Xbox360Build.Xdk;

namespace Xbox360Build.Tests.Xdk;

public sealed class XdkInstallerTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("xdk-installer").FullName;

    [Fact]
    public void Install_FolderHasOtherFiles_StopsAndKeepsThem()
    {
        // Setup
        var existing = Path.Combine(_directory, "important.txt");
        File.WriteAllText(existing, "keep me");
        File.ReadAllText(existing).ShouldBe("keep me");

        // Act
        var error = Should.Throw<XdkFolderNotEmptyException>(() => XdkInstaller.Install("/no/such/installer.exe", _directory));

        // Verify
        error.Message.ShouldBe($"{_directory} already contains files (such as important.txt) but not a finished XDK setup. Nothing was changed. "
                             + "If they are from a setup that was interrupted, remove the Docker volume yourself and run setup again.");
        File.ReadAllText(existing).ShouldBe("keep me");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }
}
