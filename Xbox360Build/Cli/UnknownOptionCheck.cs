using Spectre.Console.Cli;

namespace Xbox360Build.Cli;

/// <summary>
/// Stops at unknown options, which Spectre leaves to the command. Spectre can do this itself with "strict parsing",
/// but in version 0.57.2 that also accepts an option without its value.
/// </summary>
public sealed class UnknownOptionCheck : ICommandInterceptor
{
    public void Intercept(CommandContext context, CommandSettings settings)
    {
        var unknown = context.Remaining.Parsed.Select(option => option.Key).Concat(context.Remaining.Raw).FirstOrDefault();
        if (unknown is not null)
        {
            throw new InvalidDataException($"Unknown option: {unknown}. Add --help to see the options.");
        }
    }
}
