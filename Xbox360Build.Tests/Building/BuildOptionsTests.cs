using Spectre.Console.Cli;
using Xbox360Build.Building;
using Xbox360Build.Cli;
using Xbox360Build.Terminal;

namespace Xbox360Build.Tests.Building;

public sealed class BuildOptionsTests
{
    private readonly StringWriter _errors = new();
    private BuildOptions? _options;

    [Fact]
    public void Parse_NoOptions_UsesTheDefaults()
    {
        // Act
        var exitCode = CreateApp().Run(["build"]);

        // Verify
        exitCode.ShouldBe(0);
        _options.ShouldNotBeNull();
        _options.Configuration.ShouldBe("Release_LTCG");
        _options.IncludeDisabled.ShouldBeFalse();
        _options.Rebuild.ShouldBeFalse();
        _options.Solution.ShouldBeNull();
        _options.IsPartOfRepo.ShouldBeFalse();
        _options.LogFile.ShouldBeNull();
    }

    [Fact]
    public void Parse_AllOptions_AreRead()
    {
        // Setup
        string[] arguments =
        [
            "build",
            "--rebuild",
            "--configuration", "Debug",
            "--include-disabled",
            "--solution", @"vs2010\App.sln",
            "--part-of-repo",
            "--log", "/logs/a.log",
        ];

        // Act
        var exitCode = CreateApp().Run(arguments);

        // Verify
        exitCode.ShouldBe(0);
        _options.ShouldNotBeNull();
        _options.Configuration.ShouldBe("Debug");
        _options.IncludeDisabled.ShouldBeTrue();
        _options.Rebuild.ShouldBeTrue();
        _options.Solution.ShouldBe("vs2010/App.sln");
        _options.IsPartOfRepo.ShouldBeTrue();
        _options.LogFile.ShouldBe("/logs/a.log");
    }

    [Theory]
    [InlineData("Unknown option: --configuratoin. Add --help to see the options.", "--configuratoin")]
    [InlineData("Option 'configuration' is defined but no value has been provided.", "--configuration")]
    [InlineData("Option 'solution' is defined but no value has been provided.", "--solution", "--rebuild")]
    [InlineData("Unknown option: --rebuild. Add --help to see the options.", "--", "--rebuild")]
    [InlineData("Unknown command 'other'.", "other")]
    public void Parse_UnknownOrIncompleteOption_IsNamed(string message, params string[] arguments)
    {
        // Act
        var exitCode = CreateApp().Run(["build", .. arguments]);

        // Verify
        exitCode.ShouldBe(1);
        _errors.ToString().ShouldBe($"Error: {message}\n");
        _options.ShouldBeNull();
    }

    // The real settings of the program, with a build command that only keeps its options.
    private CommandApp CreateApp()
    {
        var app = new CommandApp();
        app.Configure(configuration =>
        {
            CommandLine.Configure(configuration, Screen.Create(_errors, useColor: false));
            configuration.AddDelegate<BuildOptions>("build", (_, options, _) =>
            {
                _options = options;
                return 0;
            });
        });

        return app;
    }
}
