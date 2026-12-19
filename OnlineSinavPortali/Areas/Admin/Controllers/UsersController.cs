using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class UsersController : AdminControllerBase
{
    private const int PageSize = 15;

    private readonly IUserRepository _userRepository;
    private readonly IUserManagementService _userService;
    private readonly IExamAttemptRepository _attempts;
    private readonly IExamAttemptService _attemptService;
    private readonly IMapper _mapper;

    public UsersController(IUserRepository userRepository, IUserManagementService userService,
        IExamAttemptRepository attempts, IExamAttemptService attemptService, IMapper mapper)
    {
        _userRepository = userRepository;
        _userService = userService;
        _attempts = attempts;
        _attemptService = attemptService;
        _mapper = mapper;
    }

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

    public async Task<IActionResult> Index(string? q, string? role, string? status, int page = 1)
    {
        bool? isActive = status switch { "aktif" => true, "pasif" => false, _ => null };

        var result = await _userRepository.SearchAsync(new UserSearchCriteria(q, role, isActive, page, PageSize));
        var items = _mapper.Map<List<UserListItemViewModel>>(result.Items);
        foreach (var item in items)
            item.IsCurrentUser = item.Id == CurrentUserId;

        return View(new UserIndexViewModel
        {
            Items = items,
            Query = q,
            Role = role,
            Status = status,
            AllRoles = await _userRepository.GetRoleNamesAsync(),
            Pager = new PagerViewModel(result.Page, result.TotalPages, result.TotalCount, PageSize)
        });
    }

    public async Task<IActionResult> Details(string id)
    {
        var user = await _userService.FindAsync(id);
        if (user is null) return MissingUser();

        // Süresi dolmuş denemeler listelenmeden önce kapatılır.
        await _attemptService.FinalizeExpiredAsync(user.Id);

        var item = _mapper.Map<UserListItemViewModel>(user);
        item.Roles = (await _userService.GetRolesAsync(user)).OrderBy(r => r).ToList();
        item.IsCurrentUser = user.Id == CurrentUserId;

        var attempts = await _attempts.GetByUserAsync(user.Id);
        item.AttemptCount = attempts.Count;

        var rows = _mapper.Map<List<AdminResultItemViewModel>>(attempts);
        foreach (var row in rows)
        {
            row.StudentName = user.FullName;
            row.UserName = user.UserName ?? string.Empty;
        }

        return View(new UserDetailsViewModel { User = item, Attempts = rows });
    }

    [HttpGet]
    public async Task<IActionResult> Create() =>
        View(new UserCreateViewModel
        {
            AllRoles = await _userRepository.GetRoleNamesAsync(),
            SelectedRoles = new List<string> { Data.AppRoles.Ogrenci }
        });

    [HttpPost]
    public async Task<IActionResult> Create(UserCreateViewModel model)
    {
        model.AllRoles = await _userRepository.GetRoleNamesAsync();
        if (model.SelectedRoles.Count == 0)
            ModelState.AddModelError(nameof(model.SelectedRoles), "En az bir rol seçmelisiniz.");

        if (ModelState.IsValid)
        {
            var result = await _userService.CreateAsync(model.FullName, model.UserName, model.Email, model.Password, model.SelectedRoles);
            if (result.Succeeded)
            {
                TempData["Success"] = $"“{model.FullName.Trim()}” kullanıcısı oluşturuldu.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
        }

        // Parola geri gönderilmez.
        model.Password = model.ConfirmPassword = string.Empty;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var user = await _userService.FindAsync(id);
        if (user is null) return MissingUser();

        return View(new UserEditViewModel
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            SelectedRoles = (await _userService.GetRolesAsync(user)).ToList(),
            AllRoles = await _userRepository.GetRoleNamesAsync(),
            IsCurrentUser = user.Id == CurrentUserId
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string id, UserEditViewModel model)
    {
        var user = await _userService.FindAsync(id);
        if (user is null) return MissingUser();

        model.Id = user.Id;
        model.UserName = user.UserName ?? string.Empty;
        model.IsCurrentUser = user.Id == CurrentUserId;
        model.AllRoles = await _userRepository.GetRoleNamesAsync();
        if (model.SelectedRoles.Count == 0)
            ModelState.AddModelError(nameof(model.SelectedRoles), "En az bir rol seçmelisiniz.");

        if (ModelState.IsValid)
        {
            var result = await _userService.UpdateAsync(id, model.FullName, model.Email, model.SelectedRoles, CurrentUserId);
            if (result.NotFound) return MissingUser();
            if (result.Succeeded)
            {
                TempData["Success"] = $"“{model.FullName.Trim()}” kullanıcısı güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
        }

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> ToggleActive(string id)
    {
        // fetch ile gelen istekler bu başlığı taşır; JSON yanıt verilir. JavaScript kapalıysa form normal çalışır.
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";

        var user = await _userService.FindAsync(id);
        if (user is null)
        {
            if (isAjax) return NotFound(new { success = false, message = "Kullanıcı bulunamadı." });
            return MissingUser();
        }

        var makeActive = !user.IsActive;
        var result = await _userService.SetActiveAsync(id, makeActive, CurrentUserId);
        if (!result.Succeeded)
        {
            if (isAjax) return Conflict(new { success = false, message = result.FirstError });
            TempData["Error"] = result.FirstError;
            return RedirectToAction(nameof(Index));
        }

        var message = makeActive
            ? $"“{user.FullName}” aktif yapıldı."
            : $"“{user.FullName}” pasife alındı; oturumu en geç 1 dakikada kapanır.";

        if (isAjax) return Json(new { success = true, isActive = makeActive, message });

        TempData["Success"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ResetPassword(string id)
    {
        var user = await _userService.FindAsync(id);
        if (user is null) return MissingUser();

        return View(new UserResetPasswordViewModel { Id = user.Id, FullName = user.FullName, UserName = user.UserName ?? string.Empty });
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(string id, UserResetPasswordViewModel model)
    {
        var user = await _userService.FindAsync(id);
        if (user is null) return MissingUser();

        model.Id = user.Id;
        model.FullName = user.FullName;
        model.UserName = user.UserName ?? string.Empty;

        if (ModelState.IsValid)
        {
            var result = await _userService.ResetPasswordAsync(id, model.NewPassword);
            if (result.Succeeded)
            {
                TempData["Success"] = $"“{user.FullName}” için yeni parola belirlendi; açık oturumları kapatılır.";
                return RedirectToAction(nameof(Details), new { id });
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error);
        }

        model.NewPassword = model.ConfirmPassword = string.Empty;
        return View(model);
    }

    private IActionResult MissingUser()
    {
        TempData["Error"] = "Kullanıcı bulunamadı.";
        return RedirectToAction(nameof(Index));
    }
}
