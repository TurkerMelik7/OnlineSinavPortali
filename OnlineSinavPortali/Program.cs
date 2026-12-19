using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Cli;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Mappings;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
// Tüm POST isteklerinde antiforgery (CSRF) doğrulaması zorunlu.
builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// ASP.NET Identity: kullanıcı (AppUser) ve rol (Admin, Ogrenci) yönetimi.
builder.Services
    .AddIdentity<AppUser, IdentityRole>(options =>
    {
        // Parola kuralları: en az 8 karakter; rakam, küçük ve büyük harf zorunlu; özel karakter zorunlu değil.
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;

        // Hesap kilitleme: 5 hatalı denemeden sonra 10 dakika (yeni kullanıcılar için de geçerli).
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddErrorDescriber<TurkishIdentityErrorDescriber>()
    .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>()
    // Parola sıfırlama belirteci (yönetici parola sıfırlaması) için gerekli.
    .AddDefaultTokenProviders();

// Güvenlik damgası (parola/rol değişikliği, kullanıcının oturumunu kapatma) 1 dakikada bir doğrulanır.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.FromMinutes(1));

// Cookie tabanlı oturum (Identity uygulama cookie'si).
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "OnlineSinavPortali.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Strict;
    // Geliştirmede http://localhost için isteğe uyar; canlıda yalnızca HTTPS.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;

    // AJAX (fetch) isteklerinde sayfaya yönlendirmek yerine 401/403 döndür;
    // tarayıcıdaki JavaScript bu durumu yakalayıp Türkçe uyarı gösterir.
    // Aksi halde yönetim alanı (/Admin) ile genel alan ayrı giriş / yetki sayfalarına yönlendirilir.
    options.Events.OnRedirectToLogin = context =>
    {
        if (IsAjax(context.Request) || IsHubPath(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        var loginPath = IsAdminPath(context.Request) ? "/Admin/Account/Login" : "/Hesap/Giris";
        var returnUrl = context.Request.PathBase + context.Request.Path + context.Request.QueryString;
        context.Response.Redirect(
            context.Request.PathBase + QueryHelpers.AddQueryString(loginPath, "returnUrl", returnUrl));
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (IsAjax(context.Request) || IsHubPath(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        var deniedPath = IsAdminPath(context.Request) ? "/Admin/Account/AccessDenied" : "/Hesap/YetkiYok";
        context.Response.Redirect(context.Request.PathBase + deniedPath);
        return Task.CompletedTask;
    };
});

builder.Services.AddAuthorization();

// Hız sınırları (IP başına; parola değiştirme oturumdaki kullanıcı başına):
//  - login: 5 dakikada en fazla 5 giriş denemesi
//  - register: 30 dakikada en fazla 10 kayıt denemesi
//  - password: 15 dakikada en fazla 5 parola değiştirme denemesi
builder.Services.AddRateLimiter(options =>
{
    static string ClientIp(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor";

    static FixedWindowRateLimiterOptions Window(int permits, TimeSpan window) =>
        new() { PermitLimit = permits, Window = window, QueueLimit = 0 };

    options.AddPolicy("login", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(ClientIp(httpContext), _ => Window(5, TimeSpan.FromMinutes(5))));

    options.AddPolicy("register", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(ClientIp(httpContext), _ => Window(10, TimeSpan.FromMinutes(30))));

    options.AddPolicy("password", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? ClientIp(httpContext),
            _ => Window(5, TimeSpan.FromMinutes(15))));

    options.OnRejected = (context, _) =>
    {
        // Hız sınırına takılan kişi, işlemi yaptığı sayfaya uyarıyla döner.
        var path = context.HttpContext.Request.Path;
        var target = path.StartsWithSegments("/Hesap/Kayit", StringComparison.OrdinalIgnoreCase) ? "/Hesap/Kayit"
            : path.StartsWithSegments("/Hesap/ParolaDegistir", StringComparison.OrdinalIgnoreCase) ? "/Hesap/Profil"
            : path.StartsWithSegments("/Admin", StringComparison.OrdinalIgnoreCase) ? "/Admin/Account/Login"
            : "/Hesap/Giris";
        context.HttpContext.Response.Redirect(context.HttpContext.Request.PathBase + target + "?limited=1");
        return ValueTask.CompletedTask;
    };
});

builder.Services.AddScoped(typeof(IRepository<>), typeof(GenericRepository<>));
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<IExamRepository, ExamRepository>();
builder.Services.AddScoped<IQuestionRepository, QuestionRepository>();
builder.Services.AddScoped<IExamAttemptRepository, ExamAttemptRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ILoginService, LoginService>();
builder.Services.AddSingleton<IExamScoringService, ExamScoringService>();
builder.Services.AddSingleton(TimeProvider.System);
// Yönetici paneli canlı güncellemeleri (SignalR). Bildirici kapsamlıdır (veritabanı sayaçlarını okur);
// cevap ilerlemesi kısıtlayıcısı tekildir (istekler arası durum tutar).
builder.Services.AddSignalR();
builder.Services.AddSingleton<AnswerProgressThrottle>();
builder.Services.AddScoped<IDashboardStatsService, DashboardStatsService>();
builder.Services.AddScoped<IExamEventNotifier, SignalRExamEventNotifier>();
builder.Services.AddScoped<IExamAttemptService, ExamAttemptService>();
builder.Services.AddScoped<IUserManagementService, UserManagementService>();
builder.Services.AddScoped<IRoleManagementService, RoleManagementService>();

// AutoMapper: lisans anahtarı yapılandırmadan ("AutoMapper:LicenseKey", user-secrets veya
// AutoMapper__LicenseKey ortam değişkeni) okunur; anahtar yoksa uygulama yine çalışır.
// Gerçek anahtar kaynak koduna / repoya YAZILMAZ.
builder.Services.AddAutoMapper(cfg =>
{
    var licenseKey = builder.Configuration["AutoMapper:LicenseKey"];
    if (!string.IsNullOrWhiteSpace(licenseKey))
        cfg.LicenseKey = licenseKey;
}, typeof(MappingProfile));

var app = builder.Build();

// Roller (Admin, Ogrenci) yoksa oluşturulur; hazır kullanıcı eklenmez.
await IdentitySeeder.SeedRolesAsync(app.Services);

// İlk yönetici hesabı: dotnet run --project OnlineSinavPortali -- create-admin
if (args.Length > 0 && args[0] == "create-admin")
{
    return await CreateAdminCommand.RunAsync(app.Services);
}

// Sunum için örnek veri: dotnet run --project OnlineSinavPortali -- seed-demo
if (args.Length > 0 && args[0] == "seed-demo")
{
    return await SeedDemoCommand.RunAsync(app.Services);
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
app.MapHub<OnlineSinavPortali.Hubs.AdminHub>("/hubs/admin");

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();


app.Run();
return 0;

// SignalR hub'ları sayfa değil; yetkisizlikte yönlendirme yerine 401/403 dönmelidir.
static bool IsHubPath(HttpRequest request) =>
    request.Path.StartsWithSegments("/hubs", StringComparison.OrdinalIgnoreCase);

// İsteğin yolu yönetim alanına (/Admin) mı ait?
static bool IsAdminPath(HttpRequest request) =>
    request.Path.StartsWithSegments("/Admin", StringComparison.OrdinalIgnoreCase);

static bool IsAjax(HttpRequest request) =>
    request.Headers.XRequestedWith == "XMLHttpRequest";
