using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Services;

/// <summary>
/// Rol yönetimi. "Admin" ve "Ogrenci" sistem rolleridir: adları değiştirilemez ve silinemez.
/// Kullanıcısı olan rol silinemez.
/// </summary>
public interface IRoleManagementService
{
    bool IsSystemRole(string? name);
    Task<OperationResult> CreateAsync(string name);
    Task<OperationResult> RenameAsync(string id, string newName);
    Task<OperationResult> DeleteAsync(string id);
}

public partial class RoleManagementService : IRoleManagementService
{
    public const int MinLength = 2;
    public const int MaxLength = 50;

    // Harf/rakamla başlar; harf, rakam, boşluk, "-" ve "_" içerebilir.
    [GeneratedRegex(@"^[\p{L}\p{N}][\p{L}\p{N} _\-]*$")]
    private static partial Regex NamePattern();

    private readonly RoleManager<IdentityRole> _roles;
    private readonly IUserRepository _userRepository;

    public RoleManagementService(RoleManager<IdentityRole> roles, IUserRepository userRepository)
    {
        _roles = roles;
        _userRepository = userRepository;
    }

    public bool IsSystemRole(string? name) =>
        name is not null && AppRoles.All.Contains(name, StringComparer.OrdinalIgnoreCase);

    public async Task<OperationResult> CreateAsync(string name)
    {
        name = (name ?? string.Empty).Trim();
        var invalid = Validate(name);
        if (invalid is not null) return OperationResult.Fail(invalid);

        if (await _roles.FindByNameAsync(name) is not null)
            return OperationResult.Fail($"'{name}' adlı bir rol zaten var.");

        var result = await _roles.CreateAsync(new IdentityRole(name));
        return result.Succeeded ? OperationResult.Ok : FromIdentity(result);
    }

    public async Task<OperationResult> RenameAsync(string id, string newName)
    {
        var role = await _roles.FindByIdAsync(id);
        if (role is null) return OperationResult.Missing("Rol bulunamadı.");

        if (IsSystemRole(role.Name))
            return OperationResult.Fail($"“{RoleDisplay.Name(role.Name)}” bir sistem rolüdür; adı değiştirilemez.");

        newName = (newName ?? string.Empty).Trim();
        var invalid = Validate(newName);
        if (invalid is not null) return OperationResult.Fail(invalid);

        var existing = await _roles.FindByNameAsync(newName);
        if (existing is not null && existing.Id != role.Id)
            return OperationResult.Fail($"'{newName}' adlı bir rol zaten var.");

        var result = await _roles.SetRoleNameAsync(role, newName);
        if (!result.Succeeded) return FromIdentity(result);
        result = await _roles.UpdateAsync(role);
        return result.Succeeded ? OperationResult.Ok : FromIdentity(result);
    }

    public async Task<OperationResult> DeleteAsync(string id)
    {
        var role = await _roles.FindByIdAsync(id);
        if (role is null) return OperationResult.Missing("Rol bulunamadı.");

        if (IsSystemRole(role.Name))
            return OperationResult.Fail($"“{RoleDisplay.Name(role.Name)}” bir sistem rolüdür; silinemez.");

        var userCount = await _userRepository.CountInRoleAsync(role.Name!);
        if (userCount > 0)
            return OperationResult.Fail($"“{RoleDisplay.Name(role.Name)}” rolünde {userCount} kullanıcı var; önce kullanıcıların rolünü değiştirin.");

        var result = await _roles.DeleteAsync(role);
        return result.Succeeded ? OperationResult.Ok : FromIdentity(result);
    }

    private static string? Validate(string name)
    {
        if (name.Length == 0) return "Rol adı boş olamaz.";
        if (name.Length < MinLength || name.Length > MaxLength)
            return $"Rol adı {MinLength} ile {MaxLength} karakter arasında olmalıdır.";
        if (!NamePattern().IsMatch(name))
            return "Rol adı harf veya rakamla başlamalı; yalnızca harf, rakam, boşluk, “-” ve “_” içerebilir.";
        return null;
    }

    private static OperationResult FromIdentity(IdentityResult result) =>
        new(false, result.Errors.Select(e => e.Description).ToList());
}
