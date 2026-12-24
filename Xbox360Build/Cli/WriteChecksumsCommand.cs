using Spectre.Console;
using Spectre.Console.Cli;
using Xbox360Build.Sharing;
using Xbox360Build.Terminal;

namespace Xbox360Build.Cli;

public sealed class WriteChecksumsCommand : Command<WriteChecksumsOptions>
{
    public override int Execute(CommandContext context, WriteChecksumsOptions options, CancellationToken cancellation)
    {
        var count = XdkChecksums.Write(options.XdkFolder, options.ChecksumFile);
        Screen.Output.WriteLine($"Wrote the checksums of {count} XDK files to {options.ChecksumFile}.", Styles.Good);
        return 0;
    }
}
