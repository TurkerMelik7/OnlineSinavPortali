using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

public class PasswordServiceTests
{
    private readonly PasswordService _service = new();
    private const string Password = "Dogru-Parola-123!";

    [Fact]
    public void Hash_DuzMetniIcermez()
    {
        var hash = _service.Hash(Password);
        Assert.DoesNotContain(Password, hash);
        Assert.StartsWith("PBKDF2$", hash);
    }

    [Fact]
    public void Verify_DogruParola_TrueDoner()
    {
        var hash = _service.Hash(Password);
        Assert.True(_service.Verify(Password, hash));
    }

    [Theory]
    [InlineData("Yanlis-Parola-123!")]
    [InlineData("dogru-parola-123!")]   // büyük/küçük harf duyarlı
    [InlineData("Dogru-Parola-123! ")]  // sondaki boşluk
    [InlineData("")]
    public void Verify_YanlisParola_FalseDoner(string wrong)
    {
        var hash = _service.Hash(Password);
        Assert.False(_service.Verify(wrong, hash));
    }

    [Fact]
    public void Hash_AyniParolaIcinFarkliHashUretir_SaltKullanilir()
    {
        var h1 = _service.Hash(Password);
        var h2 = _service.Hash(Password);
        Assert.NotEqual(h1, h2);
        Assert.True(_service.Verify(Password, h1));
        Assert.True(_service.Verify(Password, h2));
    }

    [Theory]
    [InlineData("")]
    [InlineData("duz-metin")]
    [InlineData("PBKDF2$abc$xx$yy")]
    [InlineData("PBKDF2$600000$!!gecersiz!!$!!gecersiz!!")]
    [InlineData("BASKA$600000$AAAA$AAAA")]
    public void Verify_BozukHashBicimi_FalseDonerVeHataFirlatmaz(string stored)
    {
        Assert.False(_service.Verify(Password, stored));
    }
}
