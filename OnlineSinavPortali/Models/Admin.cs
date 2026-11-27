using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class Admin
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    [Display(Name = "Kullanıcı Adı")]
    public string Username { get; set; } = string.Empty;

    // Düz metin parola SAKLANMAZ; yalnızca PBKDF2 hash değeri tutulur.
    [Required, StringLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required, StringLength(100)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
