using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Controllers;

/// <summary>Öğrenci üyeliği: kayıt, giriş, çıkış, profil.</summary>
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class HesapController : Controller
{
    private readonly UserManager<AppUser> _users;
    private readonly SignInManager<AppUser> _signInManager;
    private readonly ILoginService _login;
    private readonly IMapper _mapper;
    private readonly IExamEventNotifier _notifier;
    private readonly ILogger<HesapController> _logger;

    public HesapController(UserManager<AppUser> users, SignInManager<AppUser> signInManager,
        ILoginService login, IMapper mapper, IExamEventNotifier notifier, ILogger<HesapController> logger)
    {
        _notifier = notifier;
        _users = users;
        _signInManager = signInManager;
        _login = login;
        _mapper = mapper;
        _logger = logger;
    }

    // ---------- Kayıt ----------

    [HttpGet, AllowAnonymous]
    public IActionResult Kayit(int limited = 0)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        if (limited == 1)
            TempData["Warning"] = "Çok fazla kayıt denemesi yapıldı. Lütfen birkaç dakika sonra tekrar deneyin.";
        return View(new RegisterViewModel());
    }

    [HttpPost, AllowAnonymous]
    [EnableRateLimiting("register")]
    public async Task<IActionResult> Kayit(RegisterViewModel model)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");

        model.FullName = (model.FullName ?? string.Empty).Trim();
        model.UserName = (model.UserName ?? string.Empty).Trim();
        model.Email = (model.Email ?? string.Empty).Trim();

        if (!ModelState.IsValid)
            return ReturnRegisterView(model);

        var user = _mapper.Map<AppUser>(model);
        var created = await _users.CreateAsync(user, model.Password);
        if (!created.Succeeded)
        {
            AddIdentityErrors(created);
            return ReturnRegisterView(model);
        }

        var roleResult = await _users.AddToRoleAsync(user, AppRoles.Ogrenci);
        if (!roleResult.Succeeded)
        {
            // Rolsüz kullanıcı kalmasın.
            await _users.DeleteAsync(user);
            _logger.LogError("Öğrenci rolü atanamadı: {Errors}", string.Join("; ", roleResult.Errors.Select(e => e.Code)));
            ModelState.AddModelError(string.Empty, "Kayıt tamamlanamadı. Lütfen daha sonra tekrar deneyin.");
            return ReturnRegisterView(model);
        }

        await _signInManager.SignInAsync(user, isPersistent: false);
        _logger.LogInformation("Yeni öğrenci kaydı. Kullanıcı Id: {UserId}", user.Id);

        // Yönetici paneline canlı bildirim (hata kayıt akışını bozmaz).
        try { await _notifier.StudentRegisteredAsync(user); }
        catch (Exception ex) { _logger.LogError(ex, "Öğrenci kaydı bildirilemedi."); }

        TempData["Success"] = $"Hoş geldiniz, {user.FullName}! Kaydınız tamamlandı.";
        return RedirectToAction("Index", "Sinavlar");
    }

    // ---------- Giriş / çıkış ----------

    [HttpGet, AllowAnonymous]
    public IActionResult Giris(string? returnUrl = null, int limited = 0)
    {
        if (User.Identity?.IsAuthenticated == true)
            return LocalRedirectOrHome(returnUrl);

        ViewData["ReturnUrl"] = returnUrl;
        if (limited == 1)
            ViewData["Warning"] = "Çok fazla giriş denemesi yapıldı. Lütfen birkaç dakika sonra tekrar deneyin.";

        return View(new LoginViewModel());
    }

    [HttpPost, AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Giris(LoginViewModel model, string? returnUrl = null)
    {
        ViewData["ReturnUrl"] = returnUrl;

        if (!ModelState.IsValid)
        {
            model.Password = string.Empty;
            return View(model);
        }

        var outcome = await _login.AuthenticateAsync(model.Username, model.Password);
        if (outcome.Result != LoginResult.Succeeded)
        {
            // Kullanıcı adı/parola loglanmaz; yalnızca kaynak IP.
            _logger.LogWarning("Başarısız öğrenci girişi denemesi. IP: {Ip}", HttpContext.Connection.RemoteIpAddress);
            ModelState.AddModelError(string.Empty,
                outcome.Result == LoginResult.Inactive ? LoginMessages.Inactive : LoginMessages.Invalid);
            model.Password = string.Empty;
            return View(model);
        }

        await _login.SignInAsync(outcome.User!, model.RememberMe);
        _logger.LogInformation("Kullanıcı girişi yapıldı. Kullanıcı Id: {UserId}", outcome.User!.Id);

        return LocalRedirectOrHome(returnUrl);
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Cikis()
    {
        await _signInManager.SignOutAsync();
        TempData["Success"] = "Çıkış yaptınız.";
        return RedirectToAction("Index", "Home");
    }

    // ---------- Profil ----------

    [HttpGet, Authorize]
    public async Task<IActionResult> Profil(int limited = 0)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return await ForceSignOutAsync();

        if (limited == 1)
            TempData["Warning"] = "Çok fazla parola değiştirme denemesi yapıldı. Lütfen birkaç dakika sonra tekrar deneyin.";

        return View(new ProfilePageViewModel { Profile = _mapper.Map<ProfileViewModel>(user) });
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Profil([Bind(Prefix = nameof(ProfilePageViewModel.Profile))] ProfileViewModel model)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return await ForceSignOutAsync();

        model.FullName = (model.FullName ?? string.Empty).Trim();
        model.Email = (model.Email ?? string.Empty).Trim();

        if (ModelState.IsValid)
        {
            user.FullName = model.FullName;

            // E-posta değişirse SetEmailAsync benzersizlik denetimiyle birlikte kaydeder; değişmezse yalnızca ad güncellenir.
            var result = string.Equals(user.Email, model.Email, StringComparison.OrdinalIgnoreCase)
                ? await _users.UpdateAsync(user)
                : await _users.SetEmailAsync(user, model.Email);

            if (result.Succeeded)
            {
                // FullName claim'i cookie'de olduğundan oturum yenilenir.
                await _signInManager.RefreshSignInAsync(user);
                TempData["Success"] = "Profil bilgileriniz güncellendi.";
                return RedirectToAction(nameof(Profil));
            }

            AddIdentityErrors(result, nameof(ProfilePageViewModel.Profile) + ".");
        }

        // Hatada kullanıcının girdiği değerler korunur; salt okunur alanlar veritabanından gelir.
        var profile = _mapper.Map<ProfileViewModel>(await _users.GetUserAsync(User) ?? user);
        profile.FullName = model.FullName;
        profile.Email = model.Email;
        return View(new ProfilePageViewModel { Profile = profile });
    }

    [HttpPost, Authorize]
    [EnableRateLimiting("password")]
    public async Task<IActionResult> ParolaDegistir([Bind(Prefix = nameof(ProfilePageViewModel.Password))] ChangePasswordViewModel model)
    {
        var user = await _users.GetUserAsync(User);
        if (user is null) return await ForceSignOutAsync();

        if (ModelState.IsValid)
        {
            var result = await _users.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (result.Succeeded)
            {
                // Parola değişince güvenlik damgası yenilenir; bu oturumun düşmemesi için cookie tazelenir.
                await _signInManager.RefreshSignInAsync(user);
                TempData["Success"] = "Parolanız değiştirildi.";
                return RedirectToAction(nameof(Profil));
            }

            foreach (var error in result.Errors)
            {
                var text = error.Code == nameof(IdentityErrorDescriber.PasswordMismatch)
                    ? "Mevcut parola hatalı."
                    : error.Description;
                ModelState.AddModelError(nameof(ProfilePageViewModel.Password) + "." + PasswordFieldFor(error.Code), text);
            }
        }

        // Parola alanları geri doldurulmaz.
        return View("Profil", new ProfilePageViewModel { Profile = _mapper.Map<ProfileViewModel>(user) });
    }

    // ---------- Yetki ----------

    [HttpGet, AllowAnonymous]
    public IActionResult YetkiYok()
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    // ---------- Yardımcılar ----------

    private IActionResult ReturnRegisterView(RegisterViewModel model)
    {
        model.Password = string.Empty;
        model.ConfirmPassword = string.Empty;
        return View(model);
    }

    private IActionResult LocalRedirectOrHome(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");

    private async Task<IActionResult> ForceSignOutAsync()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction(nameof(Giris));
    }

    // Identity hatalarını ilgili form alanına bağlar (kullanıcı adı / e-posta / parola); diğerleri genel hata olur.
    private void AddIdentityErrors(IdentityResult result, string prefix = "")
    {
        foreach (var error in result.Errors)
        {
            var field = error.Code switch
            {
                nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.InvalidUserName)
                    => nameof(RegisterViewModel.UserName),
                nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.InvalidEmail)
                    => nameof(RegisterViewModel.Email),
                var code when code.StartsWith("Password", StringComparison.Ordinal)
                    => nameof(RegisterViewModel.Password),
                _ => string.Empty
            };

            ModelState.AddModelError(field.Length == 0 ? string.Empty : prefix + field, error.Description);
        }
    }

    private static string PasswordFieldFor(string code) =>
        code == nameof(IdentityErrorDescriber.PasswordMismatch)
            ? nameof(ChangePasswordViewModel.CurrentPassword)
            : nameof(ChangePasswordViewModel.NewPassword);
}
