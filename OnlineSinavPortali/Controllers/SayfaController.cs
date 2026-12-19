using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace OnlineSinavPortali.Controllers;

/// <summary>Herkese açık, düz metin sayfaları (kullanım koşulları, gizlilik politikası).</summary>
[AllowAnonymous]
public class SayfaController : Controller
{
    public IActionResult KullanimKosullari() => View();

    public IActionResult Gizlilik() => View();
}
