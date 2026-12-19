using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace OnlineSinavPortali.Models;

/// <summary>
/// Uygulama kullanıcısı (yönetici ve öğrenci). Kullanıcı adı, e-posta, parola hash'i,
/// kilitlenme ve güvenlik damgası gibi alanlar IdentityUser'dan gelir.
/// </summary>
public class AppUser : IdentityUser
{
    [Required, StringLength(100)]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    // Pasif kullanıcı giriş yapamaz.
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
