using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;

namespace OnlineSinavPortali.Repositories;

/// <summary>Kullanıcılara ilişkin sorgular (kullanıcı oluşturma/giriş işleri UserManager'dadır).</summary>
public interface IUserRepository
{
    /// <summary>Verilen roldeki aktif kullanıcı sayısı.</summary>
    Task<int> CountActiveInRoleAsync(string roleName);
}

public class UserRepository : IUserRepository
{
    private readonly ApplicationDbContext _context;

    public UserRepository(ApplicationDbContext context) => _context = context;

    public Task<int> CountActiveInRoleAsync(string roleName) =>
        (from ur in _context.UserRoles
         join r in _context.Roles on ur.RoleId equals r.Id
         join u in _context.Users on ur.UserId equals u.Id
         where r.Name == roleName && u.IsActive
         select ur.UserId).CountAsync();
}
