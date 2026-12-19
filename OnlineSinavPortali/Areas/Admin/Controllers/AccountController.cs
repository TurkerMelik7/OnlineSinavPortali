using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

[Area("Admin")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class AccountController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly ILoginService _login;
    private readonly ILogger<AccountController> _logger;

    public AccountController(UserManager<AppUser> users, SignInManager<AppUser> signInManager,
        ILoginService login, ILogger<AccountController> logger)
    {
        _users = users;
        _signInManager = signInManager;
        _login = login;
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

        // Kullanıcı adı veya e-posta + parola, kilitleme ve pasif hesap denetimi ortak serviste.
        var outcome = await _login.AuthenticateAsync(model.Username, model.Password);
        if (outcome.Result == LoginResult.Inactive)
            return FailedLogin(model, LoginMessages.Inactive);
        if (outcome.Result != LoginResult.Succeeded)
            return FailedLogin(model, LoginMessages.Invalid);

        // Parola doğru: Admin rolünde olmayan kullanıcılar panele giremez.
        var user = outcome.User!;
        if (!await _users.IsInRoleAsync(user, AppRoles.Admin))
            return FailedLogin(model, LoginMessages.Invalid);

        await _login.SignInAsync(user, model.RememberMe);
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
