using Microsoft.AspNetCore.Identity;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Services;

/// <summary>
/// Yönetici tarafından kullanıcı yönetimi: oluşturma, düzenleme, aktif/pasif, parola sıfırlama.
/// Güvenlik kuralları burada uygulanır: yönetici kendini pasife alamaz / kendi Admin rolünü kaldıramaz;
/// sistemdeki son aktif Admin pasife alınamaz ve Admin rolü kaldırılamaz.
/// </summary>
public interface IUserManagementService
{
    Task<AppUser?> FindAsync(string id);
    Task<IList<string>> GetRolesAsync(AppUser user);

    Task<OperationResult> CreateAsync(string fullName, string userName, string email, string password, IEnumerable<string> roles);
    Task<OperationResult> UpdateAsync(string id, string fullName, string email, IEnumerable<string> roles, string actingUserId);

    /// <summary>Aktif/pasif yapar. Pasife alınan kullanıcının güvenlik damgası yenilenir (oturumu en geç 1 dakikada düşer).</summary>
    Task<OperationResult> SetActiveAsync(string id, bool isActive, string actingUserId);

    Task<OperationResult> ResetPasswordAsync(string id, string newPassword);
}

public class UserManagementService : IUserManagementService
{
    private readonly UserManager<AppUser> _users;
    private readonly RoleManager<IdentityRole> _roles;
    private readonly IUserRepository _userRepository;

    public UserManagementService(UserManager<AppUser> users, RoleManager<IdentityRole> roles, IUserRepository userRepository)
    {
        _users = users;
        _roles = roles;
        _userRepository = userRepository;
    }

    public Task<AppUser?> FindAsync(string id) => _users.FindByIdAsync(id);

    public Task<IList<string>> GetRolesAsync(AppUser user) => _users.GetRolesAsync(user);

    public async Task<OperationResult> CreateAsync(string fullName, string userName, string email, string password, IEnumerable<string> roles)
    {
        var roleList = roles.Distinct().ToList();
        var roleCheck = await ValidateRolesAsync(roleList);
        if (!roleCheck.Succeeded) return roleCheck;

        var user = new AppUser
        {
            FullName = fullName.Trim(),
            UserName = userName.Trim(),
            Email = email.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var created = await _users.CreateAsync(user, password);
        if (!created.Succeeded) return FromIdentity(created);

        var added = await _users.AddToRolesAsync(user, roleList);
        if (!added.Succeeded)
        {
            // Rol atanamayan kullanıcı yarım kalmasın.
            await _users.DeleteAsync(user);
            return FromIdentity(added);
        }

        return OperationResult.Ok;
    }

    public async Task<OperationResult> UpdateAsync(string id, string fullName, string email, IEnumerable<string> roles, string actingUserId)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return OperationResult.Missing("Kullanıcı bulunamadı.");

        var newRoles = roles.Distinct().ToList();
        var roleCheck = await ValidateRolesAsync(newRoles);
        if (!roleCheck.Succeeded) return roleCheck;

        var currentRoles = await _users.GetRolesAsync(user);
        var losesAdmin = currentRoles.Contains(AppRoles.Admin) && !newRoles.Contains(AppRoles.Admin);

        if (losesAdmin)
        {
            if (user.Id == actingUserId)
                return OperationResult.Fail("Kendi Yönetici rolünüzü kaldıramazsınız.");
            if (user.IsActive && await _userRepository.CountActiveInRoleAsync(AppRoles.Admin) <= 1)
                return OperationResult.Fail("Sistemdeki son aktif yöneticinin Yönetici rolü kaldırılamaz.");
        }

        user.FullName = fullName.Trim();
        var emailResult = await _users.SetEmailAsync(user, email.Trim());
        if (!emailResult.Succeeded) return FromIdentity(emailResult);

        var updated = await _users.UpdateAsync(user);
        if (!updated.Succeeded) return FromIdentity(updated);

        var toRemove = currentRoles.Except(newRoles).ToList();
        var toAdd = newRoles.Except(currentRoles).ToList();
        if (toRemove.Count > 0)
        {
            var removed = await _users.RemoveFromRolesAsync(user, toRemove);
            if (!removed.Succeeded) return FromIdentity(removed);
        }
        if (toAdd.Count > 0)
        {
            var added = await _users.AddToRolesAsync(user, toAdd);
            if (!added.Succeeded) return FromIdentity(added);
        }

        // Roller değiştiyse açık oturumun yetkileri en geç 1 dakikada yenilensin.
        if (toRemove.Count > 0 || toAdd.Count > 0)
            await _users.UpdateSecurityStampAsync(user);

        return OperationResult.Ok;
    }

    public async Task<OperationResult> SetActiveAsync(string id, bool isActive, string actingUserId)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return OperationResult.Missing("Kullanıcı bulunamadı.");

        if (user.IsActive == isActive) return OperationResult.Ok;

        if (!isActive)
        {
            if (user.Id == actingUserId)
                return OperationResult.Fail("Kendi hesabınızı pasife alamazsınız.");

            if (await _users.IsInRoleAsync(user, AppRoles.Admin) && await _userRepository.CountActiveInRoleAsync(AppRoles.Admin) <= 1)
                return OperationResult.Fail("Sistemdeki son aktif yönetici pasife alınamaz.");
        }

        user.IsActive = isActive;
        var updated = await _users.UpdateAsync(user);
        if (!updated.Succeeded) return FromIdentity(updated);

        // Pasife alınınca güvenlik damgası yenilenir: açık oturumlar en geç 1 dakikada düşer.
        if (!isActive)
            await _users.UpdateSecurityStampAsync(user);

        return OperationResult.Ok;
    }

    public async Task<OperationResult> ResetPasswordAsync(string id, string newPassword)
    {
        var user = await _users.FindByIdAsync(id);
        if (user is null) return OperationResult.Missing("Kullanıcı bulunamadı.");

        var token = await _users.GeneratePasswordResetTokenAsync(user);
        var result = await _users.ResetPasswordAsync(user, token, newPassword); // parola kurallarını da denetler; damgayı yeniler
        if (!result.Succeeded) return FromIdentity(result);

        // Parolasını unutup kilitlenen kullanıcı yeni parolayla hemen girebilsin.
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        return OperationResult.Ok;
    }

    private async Task<OperationResult> ValidateRolesAsync(List<string> roleNames)
    {
        if (roleNames.Count == 0)
            return OperationResult.Fail("En az bir rol seçmelisiniz.");

        foreach (var name in roleNames)
            if (!await _roles.RoleExistsAsync(name))
                return OperationResult.Fail($"'{name}' rolü bulunamadı.");

        return OperationResult.Ok;
    }

    private static OperationResult FromIdentity(IdentityResult result) =>
        new(false, result.Errors.Select(e => e.Description).ToList());
}
