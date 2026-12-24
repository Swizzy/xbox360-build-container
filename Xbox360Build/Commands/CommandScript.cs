using System.Text;

namespace Xbox360Build.Commands;

/// <summary>Makes the batch file for one command, in the way MSBuild 4 and the VS2010 build rules do.</summary>
public static class CommandScript
{
    // Code page 437 is the character set of the original IBM PC: ASCII, plus 128 more characters such as å and é.
    // Wine's cmd reads batch files with it when it has no console, so the file has to be written with it too.
    // In another encoding, such as UTF-8, cmd would read an å in a file name as other characters.
    private const int CmdCodePage = 437;
    private const string LineEnd = "\r\n";

    // The label at the end is for commands that VS2010 converted from older projects: they jump to it.
    private const string Start = "@setlocal\n@set errorlevel=dummy\n@set errorlevel=\n";
    private const string End = "\n:VCEnd\nexit %errorlevel%\n";

    public static byte[] Create(string command)
    {
        var text = $"{Start}{command.ReplaceLineEndings("\n")}{End}".ReplaceLineEndings(LineEnd);
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(CmdCodePage,
                                                                      EncoderFallback.ExceptionFallback,
                                                                      DecoderFallback.ExceptionFallback)!;

        try
        {
            return encoding.GetBytes(text);
        }
        catch (EncoderFallbackException error)
        {
            var character = $"{error.CharUnknown}";
            if (error.CharUnknownHigh != default)
            {
                character = $"{error.CharUnknownHigh}{error.CharUnknownLow}";
            }

            throw new InvalidDataException($"A command has the character '{character}', which cmd cannot read in a batch file: {command}", error);
        }
    }
}
