using Spectre.Console;
using Spectre.Console.Cli;
using Xbox360Build.Terminal;
using Xbox360Build.Xdk;

namespace Xbox360Build.Cli;

/// <summary>The commands of the container.</summary>
public static class CommandLine
{
    private const int Failure = 1;

    public static int Run(IEnumerable<string> arguments, IAnsiConsole errors)
    {
        var app = new CommandApp();
        app.Configure(configuration =>
        {
            Configure(configuration, errors);

            configuration.AddCommand<InstallXdkCommand>("install-xdk")
                         .WithDescription("Sets up an XDK from its installer.");

            configuration.AddCommand<BuildCommand>("build")
                         .WithDescription("Builds a solution in the project folder.");

            configuration.AddCommand<CheckLeaksCommand>("check-leaks")
                         .WithDescription("Looks for XDK files in a git repo and all of its commits.");

            configuration.AddCommand<CheckFolderCommand>("check-folder")
                         .WithDescription("Looks for XDK files in a folder, or in the whole image.");

            configuration.AddCommand<WriteChecksumsCommand>("write-checksums")
                         .WithDescription("Writes the list of checksums that the checks compare with.");

            configuration.AddCommand<LinuxProgramCommand>("linux-command")
                         .WithDescription("Only for the stand-ins in Wine.")
                         .IsHidden();
        });

        return app.Run(arguments);
    }

    /// <summary>What all commands have in common: unknown options are errors, and errors are one line of text.</summary>
    public static void Configure(IConfigurator configuration, IAnsiConsole errors)
    {
        configuration.SetApplicationName("xbox360-build");
        configuration.UseAssemblyInformationalVersion();
        configuration.SetInterceptor(new UnknownOptionCheck());
        configuration.SetExceptionHandler((error, _) =>
        {
            var text = $"Error: {error.Message}";
            if (!IsExpected(error))
            {
                text = $"Error: {error}";
            }

            errors.WriteLine(text, Styles.Bad);
            return Failure;
        });
    }

    private static bool IsExpected(Exception error)
    {
        return error is CommandAppException
                     or InvalidXdkInstallerException
                     or XdkFolderNotEmptyException
                     or InvalidDataException
                     or IOException
                     or UnauthorizedAccessException;
    }
}
