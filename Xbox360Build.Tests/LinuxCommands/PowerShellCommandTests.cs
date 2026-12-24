using Xbox360Build.LinuxCommands;

namespace Xbox360Build.Tests.LinuxCommands;

public sealed class PowerShellCommandTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("powershell").FullName;

    [Fact]
    public void Translate_FindsScriptWithOtherCase()
    {
        // Setup
        File.WriteAllText(Path.Combine(_directory, "SetVer.ps1"), string.Empty);

        // Act
        var arguments = PowerShellCommand.Translate(["-executionpolicy", "bypass", "-file", "setver.ps1", "a.tmpl", "-Version"], _directory);

        // Verify
        arguments.ShouldBe(["-executionpolicy", "bypass", "-file", Path.Combine(_directory, "SetVer.ps1"), "a.tmpl", "-Version"]);
    }

    [Fact]
    public void Translate_WindowsPathsBecomeLinuxPaths()
    {
        // Act
        var arguments = PowerShellCommand.Translate(["-File", @"C:\src\a\b.ps1", @"C:\src\c d\", "C:"], _directory);

        // Verify
        arguments.ShouldBe(["-File", "/src/a/b.ps1", "/src/c d/", "C:"]);
    }

    [Fact]
    public void Translate_TextWithoutOption_IsACommand()
    {
        // Act
        // Windows PowerShell runs it as a command, and pwsh would look for a script file.
        var arguments = PowerShellCommand.Translate(["-NoProfile", "Get-Date", "-Format", "yyyy"], _directory);

        // Verify
        arguments.ShouldBe(["-NoProfile", "-Command", "Get-Date", "-Format", "yyyy"]);
        PowerShellCommand.Translate(["-Command", "a", "b"], _directory).ShouldBe(["-Command", "a", "b"]);
    }

    [Fact]
    public void Translate_LeavesOutTheVersionChoice()
    {
        // For pwsh this option means "show the version", so the script would not run.
        PowerShellCommand.Translate(["-Version", "3.0", "-NonInteractive", "-c", "x"], _directory).ShouldBe(["-NonInteractive", "-c", "x"]);
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }
}
