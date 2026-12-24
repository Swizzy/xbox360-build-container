using System.Text;
using Xbox360Build.CommandLines;

namespace Xbox360Build.Tests.CommandLines;

public sealed class CommandLogTests : IDisposable
{
    private const string FileName = "cl.command.1.tlog";

    private readonly string _directory = Directory.CreateTempSubdirectory("command-log").FullName;

    [Fact]
    public void Write_UsesVisualStudioFormat()
    {
        // Setup
        var path = Path.Combine(_directory, FileName);

        // Act
        CommandLog.Write(path, [new CommandLogEntry(@"C:\SRC\A.CPP", @"/c C:\SRC\A.CPP")]);

        // Verify
        byte[] expected = [.. Encoding.Unicode.GetPreamble(), .. Encoding.Unicode.GetBytes("^C:\\SRC\\A.CPP\r\n/c C:\\SRC\\A.CPP\r\n")];
        File.ReadAllBytes(path).ShouldBe(expected);
    }

    [Fact]
    public void Read_CommandOnSeveralLines_IsOneEntry()
    {
        // Setup
        var path = Path.Combine(_directory, "lib.command.1.tlog");
        File.WriteAllText(path, "^A.OBJ|B.OBJ\r\n/OUT:\"x.lib\" a.obj\r\nb.obj\r\n", Encoding.Unicode);

        // Act
        var entry = CommandLog.Read(path).ShouldHaveSingleItem();

        // Verify
        entry.Inputs.ShouldBe("A.OBJ|B.OBJ");
        entry.Command.ShouldBe("/OUT:\"x.lib\" a.obj\nb.obj");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_directory, recursive: true);
    }
}
