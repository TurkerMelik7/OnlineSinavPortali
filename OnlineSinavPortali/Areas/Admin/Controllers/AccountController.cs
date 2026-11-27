using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

[Area("Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController : Controller
{
    private const string GenericError = "Kullanıcı adı veya şifre hatalı.";
    private const string FullNameClaim = "FullName";

    // Kullanıcı adı bulunamasa da parola doğrulama süresi harcanır (kullanıcı adı sızdırmayı zorlaştırır).
    private static string? _dummyHash;

    private readonly IAdminRepository _admins;
    private readonly IPasswordService _passwords;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IAdminRepository admins, IPasswordService passwords, ILogger<AccountController> logger)
    {
        _admins = admins;
        _passwords = passwords;
        _logger = logger;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null, int limited = 0)
    {
        if (User.Identity?.IsAuthenticated == true)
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

        var username = model.Username.Trim();
        var admin = await _admins.GetByUsernameAsync(username);

        bool valid;
        if (admin is null)
        {
            _dummyHash ??= _passwords.Hash("zamanlama-icin-sahte-parola");
            _passwords.Verify(model.Password, _dummyHash);
            valid = false;
        }
        else
        {
            valid = _passwords.Verify(model.Password, admin.PasswordHash) && admin.IsActive;
        }

        if (!valid)
        {
            // Kullanıcı adı/parola loglanmaz; yalnızca kaynak IP.
            _logger.LogWarning("Başarısız yönetici girişi denemesi. IP: {Ip}", HttpContext.Connection.RemoteIpAddress);
            ModelState.AddModelError(string.Empty, GenericError);
            model.Password = string.Empty;
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, admin!.Id.ToString()),
            new(ClaimTypes.Name, admin.Username),
            new(FullNameClaim, admin.FullName)
        };
        var principal = new ClaimsPrincipal(
            new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

        var properties = new AuthenticationProperties { IsPersistent = model.RememberMe };
        if (model.RememberMe)
            properties.ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7);

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, properties);
        _logger.LogInformation("Yönetici girişi yapıldı. Yönetici Id: {AdminId}", admin.Id);

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);

        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login), new { area = "Admin" });
    }
}
