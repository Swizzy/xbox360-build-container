using System.Text;
using Xbox360Build.Commands;

namespace Xbox360Build.Tests.Commands;

public sealed class CommandScriptTests
{
    [Fact]
    public void Create_AddsStartLabelAndLastExitCodeAndUsesWindowsLineEnds()
    {
        // Act
        var script = CommandScript.Create("echo a\nif errorlevel 1 goto VCEnd\r\necho 100%%");

        // Verify
        Encoding.Latin1.GetString(script).ShouldBe(Expected("echo a\r\nif errorlevel 1 goto VCEnd\r\necho 100%%"));
    }

    [Fact]
    public void Create_UsesTheCodePageOfCmd()
    {
        // Act
        var script = CommandScript.Create("echo å");

        // Verify
        // In code page 437 the letter å is the byte 0x86. Latin1 shows each byte as the character with that number.
        Encoding.Latin1.GetString(script).ShouldBe(Expected("echo \u0086"));
    }

    [Fact]
    public void Create_CharacterThatCmdCannotRead_IsNamed()
    {
        // Act
        var error = Should.Throw<InvalidDataException>(() => CommandScript.Create("echo 漢"));

        // Verify
        error.Message.ShouldBe("A command has the character '漢', which cmd cannot read in a batch file: echo 漢");
    }

    private static string Expected(string command)
    {
        return $"@setlocal\r\n@set errorlevel=dummy\r\n@set errorlevel=\r\n{command}\r\n:VCEnd\r\nexit %errorlevel%\r\n";
    }
}
