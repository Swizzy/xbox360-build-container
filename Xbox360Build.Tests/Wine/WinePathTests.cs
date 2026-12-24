using Xbox360Build.Wine;

namespace Xbox360Build.Tests.Wine;

public sealed class WinePathTests
{
    [Theory]
    [InlineData("/src", @"C:\src")]
    [InlineData("/src/Libraries/json", @"C:\src\Libraries\json")]
    [InlineData(@"/src/Libraries/json\Release\json.lib", @"C:\src\Libraries\json\Release\json.lib")]
    [InlineData("/xdk/sdk/include", @"C:\Program Files (x86)\Microsoft Xbox 360 SDK\include")]
    [InlineData("/srcs/a", @"Z:\srcs\a")]
    [InlineData("/tmp/a.rsp", @"Z:\tmp\a.rsp")]
    [InlineData("../../source/png.c", @"..\..\source\png.c")]
    [InlineData(@"C:\src\a", @"C:\src\a")]
    public void ToWindows_ConvertsPath(string path, string expected)
    {
        WinePath.ToWindows(path).ShouldBe(expected);
    }

    [Theory]
    [InlineData(@"C:\src\Libraries\json", "/src/Libraries/json")]
    [InlineData(@"C:\Program Files (x86)\Microsoft Xbox 360 SDK\\include", "/xdk/sdk//include")]
    [InlineData(@"Z:\tmp\a", "/tmp/a")]
    [InlineData(@"Release\json.lib", "Release/json.lib")]
    [InlineData(@"/src/json\Release", "/src/json/Release")]
    public void ToLinux_ConvertsPath(string path, string expected)
    {
        WinePath.ToLinux(path).ShouldBe(expected);
    }
}
