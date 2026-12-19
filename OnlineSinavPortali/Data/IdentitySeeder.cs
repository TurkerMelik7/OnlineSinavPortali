using Microsoft.AspNetCore.Identity;

namespace OnlineSinavPortali.Data;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Ogrenci = "Ogrenci";

    public static readonly string[] All = [Admin, Ogrenci];
}

/// <summary>
/// Uygulama açılışında rolleri (Admin, Ogrenci) yoksa oluşturur.
/// Hazır kullanıcı veya parola EKLENMEZ; ilk yönetici "create-admin" komutuyla oluşturulur.
/// </summary>
public static class IdentitySeeder
{
    public static async Task SeedRolesAsync(IServiceProvider rootServices)
    {
        using var scope = rootServices.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        try
        {
            foreach (var roleName in AppRoles.All)
            {
                if (await roles.RoleExistsAsync(roleName)) continue;

                var result = await roles.CreateAsync(new IdentityRole(roleName));
                if (!result.Succeeded)
                    logger.LogError("'{Role}' rolü oluşturulamadı: {Errors}", roleName,
                        string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }
        catch (Exception ex)
        {
            // Veritabanı henüz oluşturulmamışsa (migration uygulanmamış) uygulama açılışı bozulmasın.
            logger.LogError(ex, "Roller oluşturulamadı. 'dotnet ef database update' komutunu çalıştırdınız mı?");
        }
    }
}
