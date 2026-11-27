using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Controllers;

public class HomeController : Controller
{
    // Ana adres (/) yönetim paneline yönlenir. Giriş yapmamış kullanıcıyı
    // panelin [Authorize] korumasından geçerek giriş sayfasına götürür.
    public IActionResult Index()
    {
        return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
