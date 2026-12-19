using System.IO;
using WtReplayStats.Parsing;
using Xunit;

namespace WtReplayStats.Tests;

public class BlkReaderTests
{
    [Fact]
    public void ParseFat_RejectsEmptyAndUnsupportedFiles()
    {
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(Array.Empty<byte>()));
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(new byte[] { 0x02 }));
    }

    [Fact]
    public void ParseFat_RejectsTruncatedUleb128()
    {
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(new byte[] { 0x01, 0x80 }));
    }

    [Fact]
    public void ParseFat_RejectsUleb128Overflow()
    {
        var data = new byte[] { 0x01, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02 };
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(data));
    }
}
