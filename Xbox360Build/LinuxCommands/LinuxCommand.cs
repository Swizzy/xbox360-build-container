using System.Text;
using Xbox360Build.Wine;

namespace Xbox360Build.LinuxCommands;

/// <summary>Runs a command for one of the stand-ins in Wine (shim/linux-command.c).</summary>
public static class LinuxCommand
{
    private const char Separator = '\0';

    /// <param name="argumentsFile">The program's name, its Windows folder and its arguments, each with a zero byte after it.</param>
    public static int Run(string argumentsFile)
    {
        var text = File.ReadAllText(argumentsFile, Encoding.UTF8);
        var parts = text.Split(Separator)[..^1];
        if (parts is not [string name, string folder, .. string[] arguments])
        {
            throw new InvalidDataException($"Not an arguments file of a stand-in: {argumentsFile}");
        }

        var directory = LinuxFile.Find(WinePath.ToLinux(folder));
        switch (name)
        {
            case PowerShellCommand.Name:
                return PowerShellCommand.Run(arguments, directory);
            case Robocopy.Name:
                return Robocopy.Run(arguments, directory, Console.Out);
            default:
                throw new InvalidDataException($"There is no Linux command for {name}.");
        }
    }
}
