using Xbox360Build.Xdk;

namespace Xbox360Build.Tests.Xdk;

public sealed class ManifestCopierTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("manifest-copier").FullName;

    [Fact]
    public void Apply_SourceInOtherCase_IsCopiedIntoExistingFolder()
    {
        // Setup
        Write("XDK/Include/A.h", "content");
        Directory.CreateDirectory(Path.Combine(_root, "XDK/bin"));
        File.Exists(Path.Combine(_root, "XDK/bin/b.h")).ShouldBeFalse();

        // Act
        ManifestCopier.Apply(_root, [Copy(@"XDK\include\a.H", @"XDK\BIN\b.h")]);

        // Verify
        File.ReadAllText(Path.Combine(_root, "XDK/bin/b.h")).ShouldBe("content");
    }

    [Fact]
    public void Apply_MissingSource_NamesIt()
    {
        // Act
        var error = Should.Throw<FileNotFoundException>(() => ManifestCopier.Apply(_root, [Copy(@"XDK\gone.h", @"XDK\b.h")]));

        // Verify
        error.Message.ShouldBe(@"The XDK installer's manifest copies XDK\gone.h, but it was not unpacked.");
    }

    [Fact]
    public void FindMissing_ListsOnlyFilesThatWereNotUnpacked()
    {
        // Setup
        Write("XDK/Lib/here.lib", "content");
        var present = new ManifestEntry(Language: "0000", Operation: "file", Root: "XDK", Source: @"XDK\lib\here.lib", Destination: null);
        var missing = present with { Source = @"XDK\lib\gone.lib" };

        // Act and verify
        ManifestCopier.FindMissing(_root, [present, missing]).ShouldBe([missing]);
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_root, recursive: true);
    }

    private static ManifestEntry Copy(string source, string destination)
    {
        return new ManifestEntry(Language: "0000", Operation: "copy", Root: "XDK", source, destination);
    }

    private void Write(string relativePath, string content)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
