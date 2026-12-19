using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Repositories;

/// <summary>Kullanıcı listesi araması: metin (ad, kullanıcı adı, e-posta), rol ve durum filtresi.</summary>
public record UserSearchCriteria(string? Query, string? Role, bool? IsActive, int Page, int PageSize);

/// <summary>Listede bir kullanıcı satırı: kullanıcı, rolleri ve girdiği sınav (deneme) sayısı.</summary>
public record UserListRow(AppUser User, List<string> Roles, int AttemptCount);

/// <summary>Rol satırı: rol ve içindeki kullanıcı sayısı.</summary>
public record RoleRow(string Id, string Name, int UserCount);

/// <summary>Kullanıcılara ilişkin sorgular (kullanıcı oluşturma/giriş/rol işleri UserManager'dadır).</summary>
public interface IUserRepository
{
    /// <summary>Verilen roldeki kullanıcı sayısı.</summary>
    Task<int> CountInRoleAsync(string roleName);

    /// <summary>Verilen roldeki aktif kullanıcı sayısı.</summary>
    Task<int> CountActiveInRoleAsync(string roleName);

    Task<PagedResult<UserListRow>> SearchAsync(UserSearchCriteria criteria);

    /// <summary>Verilen roldeki kullanıcılar (ad soyada göre).</summary>
    Task<List<AppUser>> GetUsersInRoleAsync(string roleName);

    /// <summary>Verilen roldeki en son kayıt olan kullanıcılar.</summary>
    Task<List<AppUser>> GetRecentInRoleAsync(string roleName, int count);

    /// <summary>Tüm roller ve her birindeki kullanıcı sayısı (ada göre).</summary>
    Task<List<RoleRow>> GetRolesWithUserCountsAsync();

    Task<List<string>> GetRoleNamesAsync();
}

public class UserRepository : IUserRepository
{
    private readonly ApplicationDbContext _context;

    public UserRepository(ApplicationDbContext context) => _context = context;

    public Task<int> CountInRoleAsync(string roleName) =>
        (from ur in _context.UserRoles
         join r in _context.Roles on ur.RoleId equals r.Id
         where r.Name == roleName
         select ur.UserId).CountAsync();

    public Task<int> CountActiveInRoleAsync(string roleName) =>
        (from ur in _context.UserRoles
         join r in _context.Roles on ur.RoleId equals r.Id
         join u in _context.Users on ur.UserId equals u.Id
         where r.Name == roleName && u.IsActive
         select ur.UserId).CountAsync();

    public async Task<PagedResult<UserListRow>> SearchAsync(UserSearchCriteria c)
    {
        var query = _context.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(c.Query))
        {
            var term = c.Query.Trim();
            query = query.Where(u => u.FullName.Contains(term)
                                     || (u.UserName != null && u.UserName.Contains(term))
                                     || (u.Email != null && u.Email.Contains(term)));
        }
        if (!string.IsNullOrWhiteSpace(c.Role))
        {
            var roleId = await _context.Roles.Where(r => r.Name == c.Role).Select(r => r.Id).FirstOrDefaultAsync();
            query = query.Where(u => _context.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == roleId));
        }
        if (c.IsActive.HasValue)
            query = query.Where(u => u.IsActive == c.IsActive.Value);

        var total = await query.CountAsync();
        var page = Math.Max(1, c.Page);
        var users = await query
            .OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
            .Skip((page - 1) * c.PageSize).Take(c.PageSize)
            .ToListAsync();

        var ids = users.Select(u => u.Id).ToList();
        var roles = await (from ur in _context.UserRoles
                           join r in _context.Roles on ur.RoleId equals r.Id
                           where ids.Contains(ur.UserId)
                           select new { ur.UserId, r.Name }).ToListAsync();
        var attemptCounts = await _context.ExamAttempts
            .Where(a => ids.Contains(a.UserId))
            .GroupBy(a => a.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count);

        var rows = users.Select(u => new UserListRow(
            u,
            roles.Where(r => r.UserId == u.Id).Select(r => r.Name!).OrderBy(n => n).ToList(),
            attemptCounts.GetValueOrDefault(u.Id))).ToList();

        return new PagedResult<UserListRow>(rows, total, page, c.PageSize);
    }

    public Task<List<AppUser>> GetUsersInRoleAsync(string roleName) =>
        (from ur in _context.UserRoles
         join r in _context.Roles on ur.RoleId equals r.Id
         join u in _context.Users on ur.UserId equals u.Id
         where r.Name == roleName
         orderby u.FullName
         select u).AsNoTracking().ToListAsync();

    public Task<List<AppUser>> GetRecentInRoleAsync(string roleName, int count) =>
        (from ur in _context.UserRoles
         join r in _context.Roles on ur.RoleId equals r.Id
         join u in _context.Users on ur.UserId equals u.Id
         where r.Name == roleName
         orderby u.CreatedAt descending
         select u).AsNoTracking().Take(count).ToListAsync();

    public async Task<List<RoleRow>> GetRolesWithUserCountsAsync()
    {
        var counts = await _context.UserRoles
            .GroupBy(ur => ur.RoleId)
            .Select(g => new { RoleId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.RoleId, x => x.Count);

        var roles = await _context.Roles.AsNoTracking().OrderBy(r => r.Name).ToListAsync();
        return roles.Select(r => new RoleRow(r.Id, r.Name!, counts.GetValueOrDefault(r.Id))).ToList();
    }

    public Task<List<string>> GetRoleNamesAsync() =>
        _context.Roles.AsNoTracking().OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync();
}
