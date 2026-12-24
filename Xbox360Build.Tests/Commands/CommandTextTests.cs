using Xbox360Build.Commands;

namespace Xbox360Build.Tests.Commands;

public sealed class CommandTextTests
{
    [Theory]
    [InlineData(@"xcopy ""/src/WebUI/WebRoot"" ""/src/_Build/Release_LTCG/WebUI"" /Q /Y /E", @"xcopy ""C:\src\WebUI\WebRoot"" ""C:\src\_Build\Release_LTCG\WebUI"" /Q /Y /E")]
    [InlineData(@"/src/Aurora/Media\BaseFramework", @"C:\src\Aurora\Media\BaseFramework")]
    [InlineData("https://example.com/src/x", "https://example.com/src/x")]
    [InlineData("tool https://example.com/src/x /src/a/b", @"tool https://example.com/src/x C:\src\a\b")]
    [InlineData(@"mkdir ""/src/a b/c""&& echo a/b", @"mkdir ""C:\src\a b\c""&& echo a/b")]
    [InlineData("del /src/a.lib /src/b.lib", @"del C:\src\a.lib C:\src\b.lib")]
    [InlineData(@"fxc /Fo""/src/a/b.fxo"" /Fd/src/a/c.pdb -I/src/inc /def:/src/x.def", @"fxc /Fo""C:\src\a\b.fxo"" /FdC:\src\a\c.pdb -IC:\src\inc /def:C:\src\x.def")]
    [InlineData("set A=/src/x;/src/y,1", @"set A=C:\src\x;C:\src\y,1")]
    [InlineData("echo x>/src/out/a.txt", @"echo x>C:\src\out\a.txt")]
    [InlineData("a/src/b", "a/src/b")]
    [InlineData(@"..\x/src/b", @"..\x/src/b")]
    [InlineData("/srcs/a", "/srcs/a")]
    [InlineData("tool /src file", "tool /src file")]
    [InlineData(@"cd ""/src""", @"cd ""C:\src""")]
    [InlineData("a \"open\nb /src/c", "a \"open\nb C:\\src\\c")]
    public void Translate_ConvertsProjectPaths(string command, string expected)
    {
        CommandText.Translate(command).ShouldBe(expected);
    }
}
