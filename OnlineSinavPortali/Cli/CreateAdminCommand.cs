using System.Text;
using Microsoft.AspNetCore.Identity;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Cli;

/// <summary>
/// Yönetici hesabını konsoldan oluşturur (UserManager ile, "Admin" rolü verilerek).
/// Parola komut satırı argümanı olarak ALINMAZ (kabuk geçmişine düşmesin diye);
/// terminalde gizli girilir, hiçbir yere yazılmaz ve yalnızca Identity hash'i saklanır.
/// Kullanıcı adı zaten varsa o kullanıcıya Admin rolü eklenmesi teklif edilir.
/// </summary>
public static class CreateAdminCommand
{
    public static async Task<int> RunAsync(IServiceProvider rootServices)
    {
        using var scope = rootServices.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

        Console.WriteLine("=== Yönetici hesabı oluştur ===");

        Console.Write("Kullanıcı adı: ");
        var username = Console.ReadLine()?.Trim() ?? string.Empty;
        if (username.Length is < 3 or > 50 || username.Any(char.IsWhiteSpace))
        {
            Console.Error.WriteLine("Hata: Kullanıcı adı 3-50 karakter olmalı ve boşluk içermemelidir.");
            return 1;
        }

        var existing = await users.FindByNameAsync(username);
        if (existing is not null)
            return await OfferAdminRoleAsync(users, existing);

        Console.Write("Ad Soyad: ");
        var fullName = Console.ReadLine()?.Trim() ?? string.Empty;
        if (fullName.Length is < 2 or > 100)
        {
            Console.Error.WriteLine("Hata: Ad Soyad 2-100 karakter olmalıdır.");
            return 1;
        }

        Console.Write("E-posta: ");
        var email = Console.ReadLine()?.Trim() ?? string.Empty;
        if (email.Length is < 5 or > 256 || !email.Contains('@'))
        {
            Console.Error.WriteLine("Hata: Geçerli bir e-posta adresi giriniz.");
            return 1;
        }

        var password = ReadSecret("Parola: ");
        var confirm = ReadSecret("Parola (tekrar): ");
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Hata: Parolalar eşleşmiyor.");
            return 1;
        }

        var user = new AppUser
        {
            UserName = username,
            Email = email,
            EmailConfirmed = true,
            FullName = fullName,
            IsActive = true
        };

        // Parola kuralları (uzunluk, rakam, büyük/küçük harf) Identity tarafından Türkçe mesajlarla denetlenir.
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
        {
            PrintErrors(created);
            return 1;
        }

        var roleResult = await users.AddToRoleAsync(user, AppRoles.Admin);
        if (!roleResult.Succeeded)
        {
            // Rolsüz kullanıcı kalmasın.
            await users.DeleteAsync(user);
            PrintErrors(roleResult);
            return 1;
        }

        Console.WriteLine($"Yönetici '{username}' oluşturuldu.");
        return 0;
    }

    private static async Task<int> OfferAdminRoleAsync(UserManager<AppUser> users, AppUser user)
    {
        if (await users.IsInRoleAsync(user, AppRoles.Admin))
        {
            Console.WriteLine("Bu kullanıcı zaten Admin rolünde; yapılacak bir işlem yok.");
            return 0;
        }

        Console.Write("Bu kullanıcı adı zaten kayıtlı. Mevcut kullanıcıya Admin rolü eklensin mi? (e/h): ");
        var answer = Console.ReadLine()?.Trim().ToLowerInvariant();
        if (answer is not ("e" or "evet"))
        {
            Console.WriteLine("İşlem iptal edildi.");
            return 1;
        }

        var result = await users.AddToRoleAsync(user, AppRoles.Admin);
        if (!result.Succeeded)
        {
            PrintErrors(result);
            return 1;
        }

        Console.WriteLine($"'{user.UserName}' kullanıcısına Admin rolü eklendi.");
        return 0;
    }

    private static void PrintErrors(IdentityResult result)
    {
        foreach (var error in result.Errors)
            Console.Error.WriteLine($"Hata: {error.Description}");
    }

    // Terminalde karakterleri ekrana yansıtmadan okur; yönlendirilmiş girdide satır okur.
    private static string ReadSecret(string prompt)
    {
        Console.Write(prompt);

        if (Console.IsInputRedirected)
        {
            var line = Console.ReadLine() ?? string.Empty;
            Console.WriteLine();
            return line;
        }

        var sb = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (sb.Length > 0) sb.Length--;
            }
            else if (!char.IsControl(key.KeyChar))
            {
                sb.Append(key.KeyChar);
            }
        }
        Console.WriteLine();
        return sb.ToString();
    }
}
