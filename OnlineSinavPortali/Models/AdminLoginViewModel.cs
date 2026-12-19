using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class AdminLoginViewModel
{
    // Kullanıcı adı veya e-posta kabul edilir.
    [Required(ErrorMessage = "Kullanıcı adı veya e-posta zorunludur.")]
    [StringLength(256)]
    [Display(Name = "Kullanıcı Adı veya E-posta")]
    public string Username { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Şifre")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Beni hatırla")]
    public bool RememberMe { get; set; }
}
