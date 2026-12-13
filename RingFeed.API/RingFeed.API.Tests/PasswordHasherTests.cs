using RingFeed.API.Security;

namespace RingFeed.API.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void DogruSifre_Dogrulanir()
    {
        var hash = PasswordHasher.Hash("güçlü-şifre-123");
        Assert.True(PasswordHasher.Verify("güçlü-şifre-123", hash));
    }

    [Fact]
    public void YanlisSifre_Reddedilir()
    {
        var hash = PasswordHasher.Hash("güçlü-şifre-123");
        Assert.False(PasswordHasher.Verify("guclu-sifre-123", hash));
    }

    [Fact]
    public void AyniSifre_HerSeferindeFarkliHashUretir()
    {
        // Rastgele salt sayesinde aynı şifrenin hash'i tahmin edilemez
        Assert.NotEqual(PasswordHasher.Hash("abc"), PasswordHasher.Hash("abc"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("duz-metin")]
    [InlineData("abc.def.ghi")]
    [InlineData("-5.AAAA.BBBB")]
    public void BozukHash_HataVermedenReddedilir(string hash)
    {
        Assert.False(PasswordHasher.Verify("herhangi", hash));
    }
}
