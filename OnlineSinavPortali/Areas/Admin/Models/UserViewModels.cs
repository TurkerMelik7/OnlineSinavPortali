using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Areas.Admin.Models;

/// <summary>Sayfalama çubuğu için ortak bilgi.</summary>
public record PagerViewModel(int Page, int TotalPages, int TotalCount, int PageSize);

public class UserListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public bool IsActive { get; set; }

    /// <summary>Türkiye saatiyle.</summary>
    public DateTime CreatedAt { get; set; }
    public int AttemptCount { get; set; }

    /// <summary>Oturumdaki yönetici bu kullanıcı mı? (kendini pasife alamaz)</summary>
    public bool IsCurrentUser { get; set; }
}

public class UserIndexViewModel
{
    public List<UserListItemViewModel> Items { get; set; } = new();
    public string? Query { get; set; }
    public string? Role { get; set; }

    /// <summary>"aktif", "pasif" veya boş (hepsi).</summary>
    public string? Status { get; set; }
    public List<string> AllRoles { get; set; } = new();
    public PagerViewModel Pager { get; set; } = new(1, 1, 0, 15);
}

public class UserCreateViewModel
{
    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Kullanıcı adı zorunludur.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "Kullanıcı adı 3 ile 50 karakter arasında olmalıdır.")]
    [Display(Name = "Kullanıcı Adı")]
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla 256 karakter olabilir.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parola zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Parola")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parola tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Parolalar eşleşmiyor.")]
    [Display(Name = "Parola Tekrarı")]
    public string ConfirmPassword { get; set; } = string.Empty;

    [Display(Name = "Roller")]
    public List<string> SelectedRoles { get; set; } = new();

    public List<string> AllRoles { get; set; } = new();
}

public class UserEditViewModel
{
    public string Id { get; set; } = string.Empty;

    /// <summary>Değiştirilemez; yalnızca gösterilir.</summary>
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ad soyad zorunludur.")]
    [StringLength(100, ErrorMessage = "Ad soyad en fazla 100 karakter olabilir.")]
    [Display(Name = "Ad Soyad")]
    public string FullName { get; set; } = string.Empty;

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla 256 karakter olabilir.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = string.Empty;

    [Display(Name = "Roller")]
    public List<string> SelectedRoles { get; set; } = new();

    public List<string> AllRoles { get; set; } = new();

    /// <summary>Kendi hesabını düzenleyen yönetici Admin rolünü kaldıramaz (formda kilitli gösterilir).</summary>
    public bool IsCurrentUser { get; set; }
}

public class UserResetPasswordViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Yeni parola zorunludur.")]
    [DataType(DataType.Password)]
    [Display(Name = "Yeni Parola")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Parola tekrarı zorunludur.")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Parolalar eşleşmiyor.")]
    [Display(Name = "Yeni Parola Tekrarı")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class UserDetailsViewModel
{
    public UserListItemViewModel User { get; set; } = new();
    public List<AdminResultItemViewModel> Attempts { get; set; } = new();
}

// ---------- Roller ----------

public class RoleListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int UserCount { get; set; }
    public bool IsSystem { get; set; }
}

public class RoleFormViewModel
{
    public string? Id { get; set; }

    [Required(ErrorMessage = "Rol adı zorunludur.")]
    [StringLength(50, MinimumLength = 2, ErrorMessage = "Rol adı 2 ile 50 karakter arasında olmalıdır.")]
    [Display(Name = "Rol Adı")]
    public string Name { get; set; } = string.Empty;
}

public class RoleUsersViewModel
{
    public RoleListItemViewModel Role { get; set; } = new();
    public List<UserListItemViewModel> Users { get; set; } = new();
}
