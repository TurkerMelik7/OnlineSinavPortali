using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Tests;

/// <summary>Gerçek Identity (UserManager/RoleManager) + Sqlite (bellekte) üzerinde kullanıcı ve rol yönetimi kuralları.</summary>
public sealed class UserManagementTests : IDisposable
{
    private const string Password = "Parola123";

    private readonly SqliteConnection _connection;
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly UserManager<AppUser> _users;
    private readonly IUserManagementService _service;
    private readonly IRoleManagementService _roleService;
    private readonly IUserRepository _repository;
    private readonly ApplicationDbContext _db;

    public UserManagementTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddDbContext<ApplicationDbContext>(o => o.UseSqlite(_connection));
        services.AddIdentity<AppUser, IdentityRole>(o =>
            {
                o.Password.RequiredLength = 8;
                o.Password.RequireDigit = true;
                o.Password.RequireLowercase = true;
                o.Password.RequireUppercase = true;
                o.Password.RequireNonAlphanumeric = false;
                o.Lockout.AllowedForNewUsers = true;
                o.User.RequireUniqueEmail = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddErrorDescriber<TurkishIdentityErrorDescriber>()
            .AddDefaultTokenProviders();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserManagementService, UserManagementService>();
        services.AddScoped<IRoleManagementService, RoleManagementService>();

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        var sp = _scope.ServiceProvider;

        _db = sp.GetRequiredService<ApplicationDbContext>();
        _db.Database.EnsureCreated();

        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var name in AppRoles.All)
            roles.CreateAsync(new IdentityRole(name)).GetAwaiter().GetResult();

        _users = sp.GetRequiredService<UserManager<AppUser>>();
        _service = sp.GetRequiredService<IUserManagementService>();
        _roleService = sp.GetRequiredService<IRoleManagementService>();
        _repository = sp.GetRequiredService<IUserRepository>();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _connection.Dispose();
    }

    private async Task<AppUser> MakeAsync(string userName, string role, bool active = true, string? fullName = null)
    {
        var result = await _service.CreateAsync(fullName ?? $"Kişi {userName}", userName, $"{userName}@test.com", Password, new[] { role });
        Assert.True(result.Succeeded, result.FirstError);
        var user = (await _users.FindByNameAsync(userName))!;
        if (!active)
        {
            user.IsActive = false;
            await _users.UpdateAsync(user);
        }
        return user;
    }

    // ---------- Kullanıcı oluşturma / güncelleme ----------

    [Fact]
    public async Task Kullanici_roluyle_olusturulur_ve_aktiftir()
    {
        var user = await MakeAsync("ali", AppRoles.Ogrenci);

        Assert.True(user.IsActive);
        Assert.Equal(new[] { AppRoles.Ogrenci }, await _users.GetRolesAsync(user));
    }

    [Fact]
    public async Task Rol_secilmeden_veya_olmayan_rolle_olusturulamaz()
    {
        var none = await _service.CreateAsync("A", "a1", "a1@test.com", Password, Array.Empty<string>());
        var missing = await _service.CreateAsync("A", "a2", "a2@test.com", Password, new[] { "Yok" });

        Assert.False(none.Succeeded);
        Assert.False(missing.Succeeded);
        Assert.Null(await _users.FindByNameAsync("a2"));
    }

    [Fact]
    public async Task Ayni_eposta_ikinci_kez_kullanilamaz_ve_zayif_parola_reddedilir()
    {
        await MakeAsync("ali", AppRoles.Ogrenci);

        var duplicate = await _service.CreateAsync("B", "veli", "ali@test.com", Password, new[] { AppRoles.Ogrenci });
        var weak = await _service.CreateAsync("C", "can", "can@test.com", "zayif", new[] { AppRoles.Ogrenci });

        Assert.False(duplicate.Succeeded);
        Assert.False(weak.Succeeded);
    }

    [Fact]
    public async Task Duzenleme_ad_eposta_ve_rolleri_gunceller()
    {
        var admin = await MakeAsync("yonetici", AppRoles.Admin);
        var user = await MakeAsync("ali", AppRoles.Ogrenci);

        var result = await _service.UpdateAsync(user.Id, "Ali Yeni", "yeni@test.com", new[] { AppRoles.Admin, AppRoles.Ogrenci }, admin.Id);

        Assert.True(result.Succeeded, result.FirstError);
        var reloaded = (await _users.FindByIdAsync(user.Id))!;
        Assert.Equal("Ali Yeni", reloaded.FullName);
        Assert.Equal("yeni@test.com", reloaded.Email);
        Assert.Equal(new[] { AppRoles.Admin, AppRoles.Ogrenci }, (await _users.GetRolesAsync(reloaded)).OrderBy(r => r));
    }

    // ---------- Güvenlik kuralları ----------

    [Fact]
    public async Task Yonetici_kendini_pasife_alamaz()
    {
        var admin1 = await MakeAsync("yonetici1", AppRoles.Admin);
        await MakeAsync("yonetici2", AppRoles.Admin); // son yönetici kuralı devreye girmesin

        var result = await _service.SetActiveAsync(admin1.Id, false, admin1.Id);

        Assert.False(result.Succeeded);
        Assert.True((await _users.FindByIdAsync(admin1.Id))!.IsActive);
    }

    [Fact]
    public async Task Yonetici_kendi_Admin_rolunu_kaldiramaz()
    {
        var admin1 = await MakeAsync("yonetici1", AppRoles.Admin);
        await MakeAsync("yonetici2", AppRoles.Admin);

        var result = await _service.UpdateAsync(admin1.Id, admin1.FullName, admin1.Email!, new[] { AppRoles.Ogrenci }, admin1.Id);

        Assert.False(result.Succeeded);
        Assert.True(await _users.IsInRoleAsync((await _users.FindByIdAsync(admin1.Id))!, AppRoles.Admin));
    }

    [Fact]
    public async Task Son_aktif_yonetici_pasife_alinamaz_ve_rolu_kaldirilamaz()
    {
        var onlyAdmin = await MakeAsync("tek", AppRoles.Admin);
        var student = await MakeAsync("ogr", AppRoles.Ogrenci);
        // Pasif bir yönetici sayıyı artırmaz: aktif yönetici hâlâ tek.
        await MakeAsync("pasifadmin", AppRoles.Admin, active: false);

        var deactivate = await _service.SetActiveAsync(onlyAdmin.Id, false, student.Id);
        var removeRole = await _service.UpdateAsync(onlyAdmin.Id, onlyAdmin.FullName, onlyAdmin.Email!, new[] { AppRoles.Ogrenci }, student.Id);

        Assert.False(deactivate.Succeeded);
        Assert.False(removeRole.Succeeded);
        var reloaded = (await _users.FindByIdAsync(onlyAdmin.Id))!;
        Assert.True(reloaded.IsActive);
        Assert.True(await _users.IsInRoleAsync(reloaded, AppRoles.Admin));
    }

    [Fact]
    public async Task Birden_fazla_aktif_yonetici_varsa_digeri_pasife_alinabilir()
    {
        var admin1 = await MakeAsync("yonetici1", AppRoles.Admin);
        var admin2 = await MakeAsync("yonetici2", AppRoles.Admin);

        var result = await _service.SetActiveAsync(admin2.Id, false, admin1.Id);

        Assert.True(result.Succeeded, result.FirstError);
        Assert.False((await _users.FindByIdAsync(admin2.Id))!.IsActive);
    }

    [Fact]
    public async Task Pasife_alinca_guvenlik_damgasi_yenilenir_aktife_alinca_yenilenmez()
    {
        var admin = await MakeAsync("yonetici", AppRoles.Admin);
        var student = await MakeAsync("ogr", AppRoles.Ogrenci);
        var before = (await _users.FindByIdAsync(student.Id))!.SecurityStamp;

        await _service.SetActiveAsync(student.Id, false, admin.Id);
        var afterDeactivate = (await _users.FindByIdAsync(student.Id))!.SecurityStamp;
        await _service.SetActiveAsync(student.Id, true, admin.Id);
        var afterActivate = (await _users.FindByIdAsync(student.Id))!.SecurityStamp;

        Assert.NotEqual(before, afterDeactivate);
        Assert.Equal(afterDeactivate, afterActivate);
    }

    [Fact]
    public async Task Olmayan_kullanici_icin_NotFound_doner()
    {
        Assert.True((await _service.SetActiveAsync("yok", false, "x")).NotFound);
        Assert.True((await _service.UpdateAsync("yok", "A", "a@a.com", new[] { AppRoles.Ogrenci }, "x")).NotFound);
        Assert.True((await _service.ResetPasswordAsync("yok", Password)).NotFound);
    }

    // ---------- Parola sıfırlama ----------

    [Fact]
    public async Task Parola_sifirlama_yeni_parolayi_gecerli_kilidi_kaldirir_ve_zayif_parolayi_reddeder()
    {
        var user = await MakeAsync("ali", AppRoles.Ogrenci);
        await _users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(10));

        var weak = await _service.ResetPasswordAsync(user.Id, "kisa");
        var ok = await _service.ResetPasswordAsync(user.Id, "YeniParola9");

        Assert.False(weak.Succeeded);
        Assert.True(ok.Succeeded, ok.FirstError);
        var reloaded = (await _users.FindByIdAsync(user.Id))!;
        Assert.True(await _users.CheckPasswordAsync(reloaded, "YeniParola9"));
        Assert.False(await _users.CheckPasswordAsync(reloaded, Password));
        Assert.False(await _users.IsLockedOutAsync(reloaded));
    }

    // ---------- Rol yönetimi ----------

    [Fact]
    public async Task Sistem_rolleri_yeniden_adlandirilamaz_ve_silinemez()
    {
        var admin = await _db.Roles.FirstAsync(r => r.Name == AppRoles.Admin);

        Assert.False((await _roleService.RenameAsync(admin.Id, "Yonetici")).Succeeded);
        Assert.False((await _roleService.DeleteAsync(admin.Id)).Succeeded);
        Assert.True(_roleService.IsSystemRole("admin"));
        Assert.True(_roleService.IsSystemRole("Ogrenci"));
        Assert.False(_roleService.IsSystemRole("Egitmen"));
    }

    [Fact]
    public async Task Rol_eklenir_adi_degisir_ve_kullanicisiz_silinir()
    {
        Assert.True((await _roleService.CreateAsync("  Egitmen ")).Succeeded);
        var role = await _db.Roles.FirstAsync(r => r.Name == "Egitmen");

        Assert.True((await _roleService.RenameAsync(role.Id, "Gozetmen")).Succeeded);
        Assert.Equal("Gozetmen", (await _db.Roles.FindAsync(role.Id))!.Name);

        Assert.True((await _roleService.DeleteAsync(role.Id)).Succeeded);
        Assert.False(await _db.Roles.AnyAsync(r => r.Id == role.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("A")]
    [InlineData("-baslangic")]
    [InlineData("rol<script>")]
    public async Task Gecersiz_rol_adlari_reddedilir(string name) =>
        Assert.False((await _roleService.CreateAsync(name)).Succeeded);

    [Fact]
    public async Task Cok_uzun_rol_adi_reddedilir() =>
        Assert.False((await _roleService.CreateAsync(new string('a', 51))).Succeeded);

    [Fact]
    public async Task Rol_adi_buyuk_kucuk_harf_duyarsiz_benzersizdir()
    {
        await _roleService.CreateAsync("Egitmen");

        Assert.False((await _roleService.CreateAsync("egitmen")).Succeeded);
        Assert.False((await _roleService.CreateAsync("OGRENCI")).Succeeded);

        await _roleService.CreateAsync("Gozetmen");
        var gozetmen = await _db.Roles.FirstAsync(r => r.Name == "Gozetmen");
        Assert.False((await _roleService.RenameAsync(gozetmen.Id, "EGITMEN")).Succeeded);
    }

    [Fact]
    public async Task Kullanicisi_olan_rol_silinemez()
    {
        await _roleService.CreateAsync("Egitmen");
        var user = await MakeAsync("ali", AppRoles.Ogrenci);
        await _users.AddToRoleAsync(user, "Egitmen");
        var role = await _db.Roles.FirstAsync(r => r.Name == "Egitmen");

        var result = await _roleService.DeleteAsync(role.Id);

        Assert.False(result.Succeeded);
        Assert.Contains("1 kullanıcı", result.FirstError);
    }

    // ---------- Kullanıcı arama (repository) ----------

    [Fact]
    public async Task Kullanici_aramasi_metin_rol_ve_duruma_gore_suzer_ve_sayfalar()
    {
        await MakeAsync("ali", AppRoles.Ogrenci, fullName: "Ali Yılmaz");
        await MakeAsync("ayse", AppRoles.Ogrenci, fullName: "Ayşe Demir");
        await MakeAsync("pasif1", AppRoles.Ogrenci, active: false, fullName: "Pasif Kişi");
        await MakeAsync("yonetici", AppRoles.Admin, fullName: "Yönetici Kişi");

        var all = await _repository.SearchAsync(new UserSearchCriteria(null, null, null, 1, 3));
        var byName = await _repository.SearchAsync(new UserSearchCriteria("Demir", null, null, 1, 10));
        var byEmail = await _repository.SearchAsync(new UserSearchCriteria("ali@test", null, null, 1, 10));
        var admins = await _repository.SearchAsync(new UserSearchCriteria(null, AppRoles.Admin, null, 1, 10));
        var passive = await _repository.SearchAsync(new UserSearchCriteria(null, null, false, 1, 10));
        var page2 = await _repository.SearchAsync(new UserSearchCriteria(null, null, null, 2, 3));

        Assert.Equal(4, all.TotalCount);
        Assert.Equal(3, all.Items.Count);
        Assert.Equal(2, all.TotalPages);
        Assert.Single(page2.Items);
        Assert.Equal("ayse", Assert.Single(byName.Items).User.UserName);
        Assert.Equal("ali", Assert.Single(byEmail.Items).User.UserName);
        Assert.Equal("yonetici", Assert.Single(admins.Items).User.UserName);
        Assert.Equal("pasif1", Assert.Single(passive.Items).User.UserName);
        Assert.Equal(new[] { AppRoles.Admin }, admins.Items[0].Roles);
    }

    [Fact]
    public async Task Rol_listesi_kullanici_sayilarini_ve_son_kayitlari_verir()
    {
        await MakeAsync("a1", AppRoles.Ogrenci);
        await MakeAsync("a2", AppRoles.Ogrenci);
        await MakeAsync("y1", AppRoles.Admin);

        var roles = await _repository.GetRolesWithUserCountsAsync();
        var recent = await _repository.GetRecentInRoleAsync(AppRoles.Ogrenci, 1);

        Assert.Equal(2, roles.Single(r => r.Name == AppRoles.Ogrenci).UserCount);
        Assert.Equal(1, roles.Single(r => r.Name == AppRoles.Admin).UserCount);
        Assert.Single(recent);
        Assert.Equal(2, await _repository.CountInRoleAsync(AppRoles.Ogrenci));
    }
}
