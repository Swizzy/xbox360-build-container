using Microsoft.Build.Framework;
using Xbox360Build.CommandLines;
using Xbox360Build.Linking;
using Xbox360Build.Projects;

namespace Xbox360Build.Tasks;

/// <summary>Turns a linked program or DLL into a .xex file with the XDK's imagexex.</summary>
public sealed class XboxImageXex : XboxToolTask
{
    protected override bool Run(ProjectSettings project, OptionRules rules)
    {
        var settings = project.Definition("ImageXex");
        var command = ImageXexCommand.Create(settings, rules);
        if (command.IgnoredOptions.Length > 0)
        {
            LogInformation($"  Note: the ImageXex options '{command.IgnoredOptions}' are not used. The XDK's build rules ignore them in VS2010 too.");
        }

        var outputFile = settings["ImageXexOutput"];
        CreateFolderFor(outputFile);
        if (!RunToolWithArguments(project, "imagexex.exe", command.Arguments))
        {
            return false;
        }

        LogInformation($"  Created {FullPath(outputFile)}");
        return true;
    }
}
