using Xbox360Build.Xdk;

namespace Xbox360Build.Tests.Xdk;

public class XdkManifestTests
{
    [Fact]
    public void Parse_CopyRow_HasSourceAndDestination()
    {
        // Act
        var entry = XdkManifest.Parse(new StringReader(@"0000,dev,copy,XDK,XDK\a\excpt.h,XDK\include\xbox\excpt.h,,2,X")).ShouldHaveSingleItem();

        // Verify
        entry.Operation.ShouldBe("copy");
        entry.Source.ShouldBe(@"XDK\a\excpt.h");
        entry.Destination.ShouldBe(@"XDK\include\xbox\excpt.h");
    }

    [Fact]
    public void Parse_FileRow_HasNoDestination()
    {
        // Act
        var entry = XdkManifest.Parse(new StringReader(@"0409,common,file,XDK,XDK\bin\win32\xui2bin.exe,,5,X")).ShouldHaveSingleItem();

        // Verify
        entry.Language.ShouldBe("0409");
        entry.Destination.ShouldBeNull();
    }

    [Fact]
    public void SelectCopies_SkipsJapanese()
    {
        // Setup
        const string manifest = "0000,dev,copy,XDK,a,b,,2,X\n0409,dev,copy,XDK,c,d,,2,X\n0411,dev,copy,XDK,e,f,,2,X\n0000,dev,file,XDK,g,,2,X\n";

        // Act
        var copies = XdkManifest.SelectCopies(XdkManifest.Parse(new StringReader(manifest)));

        // Verify
        copies.Select(entry => entry.Source).ShouldBe(["a", "c"]);
    }
}
