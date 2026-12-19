using System.IO;
using WtReplayStats.Parsing;
using Xunit;

namespace WtReplayStats.Tests;

public class BrDatabaseTests
{
    [Fact]
    public void LoadsEmbeddedDatabase()
    {
        var db = BrDatabase.LoadDefault();
        Assert.True(db.Count > 3000, $"base trop petite : {db.Count}");
    }

    [Theory]
    [InlineData("us_m18_hellcat", "realistic", 6.0)]
    [InlineData("us_m18_hellcat", "arcade", 5.3)]
    [InlineData("germ_pzkpfw_VI_ausf_h1_tiger", "realistic", 5.7)]
    [InlineData("germ_pzkpfw_V_ausf_d_panther", "realistic", 5.3)]
    [InlineData("caudron_cr714", "realistic", 1.3)]
    [InlineData("p-51d-30_usaaf_korea", "realistic", 5.0)]
    public void KnownVehiclesResolveToExpectedBr(string vehicle, string mode, double expected)
    {
        var db = BrDatabase.LoadDefault();
        Assert.Equal(expected, db.GetBr(vehicle, mode));
    }

    [Fact]
    public void UnknownVehicleReturnsNull()
    {
        var db = BrDatabase.LoadDefault();
        Assert.Null(db.GetBr("vehicule_qui_nexiste_pas", "realistic"));
    }
}

public class BlkReaderTests
{
    [Fact]
    public void RejectsNonFatBlk()
    {
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(new byte[] { 0x03, 0x00 }));
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(Array.Empty<byte>()));
    }

    [Fact]
    public void RejectsTruncatedUleb128()
    {
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(new byte[] { 0x01, 0x80 }));
    }

    [Fact]
    public void RejectsUleb128Overflow()
    {
        var data = new byte[] { 0x01, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x02 };
        Assert.Throws<InvalidDataException>(() => BlkReader.ParseFat(data));
    }
}
