using Spectre.Console;

namespace Xbox360Build.Terminal;

public static class Styles
{
    public static Style Step { get; } = new(Color.Blue, decoration: Decoration.Bold);

    public static Style Good { get; } = new(Color.Green);

    public static Style Warning { get; } = new(Color.Yellow);

    public static Style Bad { get; } = new(Color.Red);
}
