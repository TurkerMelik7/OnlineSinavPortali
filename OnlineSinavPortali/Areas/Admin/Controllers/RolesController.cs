using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class RolesController : AdminControllerBase
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleManagementService _roleService;
    private readonly IMapper _mapper;

    public RolesController(IUserRepository userRepository, IRoleManagementService roleService, IMapper mapper)
    {
        _userRepository = userRepository;
        _roleService = roleService;
        _mapper = mapper;
    }

    public async Task<IActionResult> Index() =>
        View(_mapper.Map<List<RoleListItemViewModel>>(await _userRepository.GetRolesWithUserCountsAsync()));

    // Bir roldeki kullanıcılar
    public async Task<IActionResult> Details(string id)
    {
        var role = (await _userRepository.GetRolesWithUserCountsAsync()).FirstOrDefault(r => r.Id == id);
        if (role is null) return MissingRole();

        var users = await _userRepository.GetUsersInRoleAsync(role.Name);
        return View(new RoleUsersViewModel
        {
            Role = _mapper.Map<RoleListItemViewModel>(role),
            Users = _mapper.Map<List<UserListItemViewModel>>(users)
        });
    }

    [HttpGet]
    public IActionResult Create() => View(new RoleFormViewModel());

    [HttpPost]
    public async Task<IActionResult> Create(RoleFormViewModel model)
    {
        if (ModelState.IsValid)
        {
            var result = await _roleService.CreateAsync(model.Name);
            if (result.Succeeded)
            {
                TempData["Success"] = $"“{model.Name.Trim()}” rolü oluşturuldu.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(nameof(model.Name), error);
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(string id)
    {
        var role = (await _userRepository.GetRolesWithUserCountsAsync()).FirstOrDefault(r => r.Id == id);
        if (role is null) return MissingRole();

        if (_roleService.IsSystemRole(role.Name))
        {
            TempData["Error"] = $"“{RoleDisplay.Name(role.Name)}” bir sistem rolüdür; adı değiştirilemez.";
            return RedirectToAction(nameof(Index));
        }

        return View(new RoleFormViewModel { Id = role.Id, Name = role.Name });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(string id, RoleFormViewModel model)
    {
        model.Id = id;
        if (ModelState.IsValid)
        {
            var result = await _roleService.RenameAsync(id, model.Name);
            if (result.NotFound) return MissingRole();
            if (result.Succeeded)
            {
                TempData["Success"] = $"Rol adı “{model.Name.Trim()}” olarak güncellendi.";
                return RedirectToAction(nameof(Index));
            }
            foreach (var error in result.Errors)
                ModelState.AddModelError(nameof(model.Name), error);
        }
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(string id)
    {
        var result = await _roleService.DeleteAsync(id);
        if (result.NotFound) return MissingRole();

        if (result.Succeeded) TempData["Success"] = "Rol silindi.";
        else TempData["Error"] = result.FirstError;
        return RedirectToAction(nameof(Index));
    }

    private IActionResult MissingRole()
    {
        TempData["Error"] = "Rol bulunamadı.";
        return RedirectToAction(nameof(Index));
    }
}
