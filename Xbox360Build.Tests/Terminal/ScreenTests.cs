using Spectre.Console;
using Xbox360Build.Terminal;

namespace Xbox360Build.Tests.Terminal;

public sealed class ScreenTests
{
    private readonly StringWriter _output = new();

    [Fact]
    public void WriteLine_LongLineWithoutColor_StaysAsItIs()
    {
        // Setup
        var line = $"  [00:01] C:\\src\\{new string('å', 500)} {new string('b', 500)}  end";

        // Act
        Screen.Create(_output, useColor: false).WriteLine(line, Styles.Bad);

        // Verify
        _output.ToString().ShouldBe($"{line}\n");
    }

    [Fact]
    public void WriteLine_WithColor_AddsOnlyTheColor()
    {
        // Act
        Screen.Create(_output, useColor: true).WriteLine("[done]", Styles.Good);

        // Verify
        _output.ToString().ShouldBe("\u001b[32m[done]\u001b[0m\n");
    }
}
