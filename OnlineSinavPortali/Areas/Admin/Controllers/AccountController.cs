using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

[Area("Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController : Controller
{
    private const string GenericError = "Kullanıcı adı veya parola hatalı. Çok sayıda hatalı denemede hesap geçici olarak kilitlenir.";
    private const string InactiveError = "Hesabınız kullanıma kapatılmıştır. Lütfen sistem yöneticisiyle iletişime geçin.";

    // Kullanıcı bulunamasa da parola doğrulama süresi harcanır (kullanıcı varlığını sızdırmayı zorlaştırır).
    private static string? _dummyHash;

    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<AppUser> users, SignInManager<AppUser> signInManager,
        ILogger<AccountController> logger)
    {
        _users = users;
        _signInManager = signInManager;
        _logger = logger;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null, int limited = 0)
    {
        // Zaten yönetici olarak girmişse panele git; başka rolde ise giriş formu gösterilir.
        if (User.IsInRole(AppRoles.Admin))
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });

        ViewData["ReturnUrl"] = returnUrl;
        if (limited == 1)
            ViewData["Warning"] = "Çok fazla giriş denemesi yapıldı. Lütfen birkaç dakika sonra tekrar deneyin.";

        return View(new AdminLoginViewModel());
    }

    [HttpPost, AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(AdminLoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
            return View(model);

        // Kullanıcı adı veya e-posta ile giriş.
        var login = model.Username.Trim();
        var user = await _users.FindByNameAsync(login)
                   ?? (login.Contains('@') ? await _users.FindByEmailAsync(login) : null);

        if (user is null)
        {
            _dummyHash ??= _users.PasswordHasher.HashPassword(new AppUser(), "Zamanlama-Icin-Sahte-Parola-1");
            _users.PasswordHasher.VerifyHashedPassword(new AppUser(), _dummyHash, model.Password);
            return FailedLogin(model, GenericError);
        }

        // Hatalı denemeler sayılır; 5. hatadan sonra hesap 10 dakika kilitlenir.
        var check = await _signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: true);

        if (check.IsLockedOut)
            return FailedLogin(model, GenericError);
        if (!check.Succeeded)
            return FailedLogin(model, GenericError);

        // Parola doğru: pasif hesap ve Admin rolünde olmayan kullanıcılar panele giremez.
        if (!user.IsActive)
            return FailedLogin(model, InactiveError);
        if (!await _users.IsInRoleAsync(user, AppRoles.Admin))
            return FailedLogin(model, GenericError);

        var properties = new Microsoft.AspNetCore.Authentication.AuthenticationProperties
        {
            IsPersistent = model.RememberMe
        };
        if (model.RememberMe)
            properties.ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7);

        await _signInManager.SignInAsync(user, properties);
        _logger.LogInformation("Yönetici girişi yapıldı. Kullanıcı Id: {UserId}", user.Id);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Login), new { area = "Admin" });
    }

    // Giriş yapmış ama Admin rolünde olmayan kullanıcıların düştüğü "Yetkiniz yok" sayfası.
    [HttpGet, AllowAnonymous]
    public IActionResult AccessDenied()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private IActionResult FailedLogin(AdminLoginViewModel model, string message)
    {
        // Kullanıcı adı/parola loglanmaz; yalnızca kaynak IP.
        _logger.LogWarning("Başarısız yönetici girişi denemesi. IP: {Ip}", HttpContext.Connection.RemoteIpAddress);
        ModelState.AddModelError(string.Empty, message);
        model.Password = string.Empty;
        return View(model);
    }
}
