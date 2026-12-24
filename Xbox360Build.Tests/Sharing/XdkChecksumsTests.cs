using Xbox360Build.Sharing;

namespace Xbox360Build.Tests.Sharing;

public sealed class XdkChecksumsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("checksum-tests").FullName;
    private readonly string _xdk;
    private readonly string _file;

    public XdkChecksumsTests()
    {
        _xdk = Directory.CreateDirectory(Path.Combine(_root, "xdk")).FullName;
        _file = Path.Combine(_root, "checksums.txt");
    }

    [Fact]
    public void Write_ListsOnlySortedChecksums()
    {
        // Setup
        File.WriteAllText(Path.Combine(_xdk, "a.txt"), "a\r\n");
        File.WriteAllText(Path.Combine(_xdk, "b.txt"), "b");
        File.WriteAllText(Path.Combine(_xdk, "same.txt"), "b");
        File.Exists(_file).ShouldBeFalse();

        // Act
        var count = XdkChecksums.Write(_xdk, _file);

        // Verify
        count.ShouldBe(3);

        string[] expected =
        [
            "# SHA-256 checksums of the files of an XDK, to check that none of them gets into this repo or the image.",
            "3E23E8160039594A33894F6564E1B1348BBD7A0088D42C4ACB73EEAED59C009D",
            "87428FC522803D31065E7BCE3CF03FE475096631E5E07BBD7A0FDE60C4CF25C7",
            "8E4621379786EF42A4FEC155CD525C291DD7DB3C1FDE3478522F4F61C03FD1BD",
        ];

        File.ReadAllLines(_file).ShouldBe(expected);
        XdkChecksums.Read(_file).Count.ShouldBe(3);
    }

    [Fact]
    public void Write_NoXdkFiles_Throws()
    {
        // Act
        var error = Should.Throw<InvalidDataException>(() => XdkChecksums.Write(_xdk, _file));

        // Verify
        error.Message.ShouldBe($"There are no XDK files in {_xdk}. Run the setup-xdk script first.");
        File.Exists(_file).ShouldBeFalse();
    }

    [Fact]
    public void Read_OtherText_Throws()
    {
        // Setup
        File.WriteAllText(_file, "# comment\nother text\n");

        // Act
        var error = Should.Throw<InvalidDataException>(() => XdkChecksums.Read(_file));

        // Verify
        error.Message.ShouldBe($"{_file} is not a list of checksums, because it contains this line: other text");
    }

    [Fact]
    public void Read_NoChecksums_Throws()
    {
        // Setup
        File.WriteAllText(_file, "# comment\n");

        // Act
        var error = Should.Throw<InvalidDataException>(() => XdkChecksums.Read(_file));

        // Verify
        error.Message.ShouldBe($"There are no checksums in {_file}.");
    }

    public void Dispose()
    {
        // Cleanup
        Directory.Delete(_root, recursive: true);
    }
}
