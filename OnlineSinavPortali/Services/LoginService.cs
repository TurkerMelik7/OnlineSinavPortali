using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Services;

/// <summary>Giriş sayfalarında (yönetici ve öğrenci) ortak kullanılan Türkçe mesajlar.</summary>
public static class LoginMessages
{
    // Kullanıcı yok, parola yanlış veya hesap kilitli: hepsinde aynı mesaj (kullanıcı varlığı belli olmasın).
    public const string Invalid = "Kullanıcı adı veya parola hatalı. Çok sayıda hatalı denemede hesap geçici olarak kilitlenir.";
    // Yalnızca parola doğruyken gösterilir; bu yüzden kullanıcı varlığını sızdırmaz.
    public const string Inactive = "Hesabınız kullanıma kapatılmıştır. Lütfen sistem yöneticisiyle iletişime geçin.";
}

public enum LoginResult { Succeeded, InvalidCredentials, Inactive }

public record LoginOutcome(LoginResult Result, AppUser? User);

public interface ILoginService
{
    /// <summary>Kullanıcı adı veya e-posta + parola doğrular (kilitleme sayacı işler). Oturum AÇMAZ.</summary>
    Task<LoginOutcome> AuthenticateAsync(string login, string password);

    /// <summary>Oturum açar; "beni hatırla" işaretliyse cookie 7 gün kalıcıdır.</summary>
    Task SignInAsync(AppUser user, bool rememberMe);
}

public class LoginService : ILoginService
{
    // Kullanıcı bulunamasa da parola doğrulama süresi harcanır (kullanıcı adı sızdırmayı zorlaştırır).
    private static string? _dummyHash;

    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signInManager;

    public LoginService(UserManager<AppUser> users, SignInManager<AppUser> signInManager)
    {
        _users = users;
        _signInManager = signInManager;
    }

    public async Task<LoginOutcome> AuthenticateAsync(string login, string password)
    {
        login = login.Trim();
        var user = await _users.FindByNameAsync(login)
                   ?? (login.Contains('@') ? await _users.FindByEmailAsync(login) : null);

        if (user is null)
        {
            _dummyHash ??= _users.PasswordHasher.HashPassword(new AppUser(), "Zamanlama-Icin-Sahte-Parola-1");
            _users.PasswordHasher.VerifyHashedPassword(new AppUser(), _dummyHash, password);
            return new LoginOutcome(LoginResult.InvalidCredentials, null);
        }

        // Hatalı denemeler sayılır; 5. hatadan sonra hesap 10 dakika kilitlenir.
        var check = await _signInManager.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (!check.Succeeded)
            return new LoginOutcome(LoginResult.InvalidCredentials, null);

        return user.IsActive
            ? new LoginOutcome(LoginResult.Succeeded, user)
            : new LoginOutcome(LoginResult.Inactive, null);
    }

    public Task SignInAsync(AppUser user, bool rememberMe)
    {
        var properties = new AuthenticationProperties { IsPersistent = rememberMe };
        if (rememberMe)
            properties.ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7);

        return _signInManager.SignInAsync(user, properties);
    }
}
