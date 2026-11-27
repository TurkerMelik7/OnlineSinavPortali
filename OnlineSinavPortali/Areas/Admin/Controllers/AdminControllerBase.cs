using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

/// <summary>
/// Yönetim alanındaki tüm denetleyicilerin tabanı. Giriş yapmamış kullanıcılar
/// giriş sayfasına yönlendirilir. Çıkış sonrası geri tuşuyla eski sayfa gösterilmesin
/// diye yanıtlar önbelleğe alınmaz.
/// </summary>
[Area("Admin")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public abstract class AdminControllerBase : Controller
{
}
