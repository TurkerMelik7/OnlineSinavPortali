using System.Text;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Cli;

/// <summary>
/// İlk yönetici hesabını konsoldan oluşturur.
/// Parola komut satırı argümanı olarak ALINMAZ (kabuk geçmişine düşmesin diye);
/// terminalde gizli girilir, hiçbir yere yazılmaz ve yalnızca hash'i saklanır.
/// </summary>
public static class CreateAdminCommand
{
    private const int MinPasswordLength = 10;

    public static async Task<int> RunAsync(IServiceProvider rootServices)
    {
        using var scope = rootServices.CreateScope();
        var admins = scope.ServiceProvider.GetRequiredService<IAdminRepository>();
        var passwords = scope.ServiceProvider.GetRequiredService<IPasswordService>();

        Console.WriteLine("=== Yönetici hesabı oluştur ===");

        Console.Write("Kullanıcı adı: ");
        var username = Console.ReadLine()?.Trim() ?? string.Empty;
        if (username.Length is < 3 or > 50 || username.Any(char.IsWhiteSpace))
        {
            Console.Error.WriteLine("Hata: Kullanıcı adı 3-50 karakter olmalı ve boşluk içermemelidir.");
            return 1;
        }

        if (await admins.GetByUsernameAsync(username) is not null)
        {
            Console.Error.WriteLine("Hata: Bu kullanıcı adı zaten kayıtlı.");
            return 1;
        }

        Console.Write("Ad Soyad: ");
        var fullName = Console.ReadLine()?.Trim() ?? string.Empty;
        if (fullName.Length is < 2 or > 100)
        {
            Console.Error.WriteLine("Hata: Ad Soyad 2-100 karakter olmalıdır.");
            return 1;
        }

        var password = ReadSecret($"Parola (en az {MinPasswordLength} karakter): ");
        if (password.Length < MinPasswordLength)
        {
            Console.Error.WriteLine($"Hata: Parola en az {MinPasswordLength} karakter olmalıdır.");
            return 1;
        }

        var confirm = ReadSecret("Parola (tekrar): ");
        if (!string.Equals(password, confirm, StringComparison.Ordinal))
        {
            Console.Error.WriteLine("Hata: Parolalar eşleşmiyor.");
            return 1;
        }

        await admins.AddAsync(new Admin
        {
            Username = username,
            FullName = fullName,
            PasswordHash = passwords.Hash(password),
            IsActive = true
        });
        await admins.SaveChangesAsync();

        Console.WriteLine($"Yönetici '{username}' oluşturuldu.");
        return 0;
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
