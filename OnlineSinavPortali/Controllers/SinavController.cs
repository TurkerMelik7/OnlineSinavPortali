using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Controllers;

/// <summary>Sınava girme akışı: başlat, çöz, cevap kaydet, teslim et, sonuç. Yalnızca "Ogrenci" rolü.</summary>
[Authorize(Roles = AppRoles.Ogrenci)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SinavController : Controller
{
    private readonly IExamAttemptService _service;
    private readonly IMapper _mapper;

    public SinavController(IExamAttemptService service, IMapper mapper)
    {
        _service = service;
        _mapper = mapper;
    }

    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    // POST /Sinav/Basla/5
    [HttpPost]
    public async Task<IActionResult> Basla(int id)
    {
        var result = await _service.StartAsync(UserId, id);

        return result.Status switch
        {
            // Yeni veya mevcut deneme: çözme sayfası, teslim edilmişse oradan sonuca yönlenir.
            StartAttemptStatus.Started or StartAttemptStatus.AlreadyExists
                => RedirectToAction(nameof(Coz), new { attemptId = result.AttemptId }),
            _ => BackToDetail(id, result.Message ?? "Sınava başlanamadı.")
        };
    }

    // GET /Sinav/Coz/12
    [HttpGet("Sinav/Coz/{attemptId:int}")]
    public async Task<IActionResult> Coz(int attemptId)
    {
        var attempt = await _service.GetOwnedAttemptAsync(UserId, attemptId);
        if (attempt is null) return NotFoundPage();
        if (attempt.SubmittedAt is not null) return RedirectToAction(nameof(Sonuc), new { attemptId });

        return View(_mapper.Map<ExamSolveViewModel>(attempt));
    }

    // POST /Sinav/CevapKaydet  (fetch, JSON gövde, antiforgery başlıkta)
    [HttpPost]
    public async Task<IActionResult> CevapKaydet([FromBody] SaveAnswerRequest request)
    {
        var status = await _service.SaveAnswerAsync(UserId, request.AttemptId, request.QuestionId, request.OptionId);
        var resultUrl = Url.Action(nameof(Sonuc), new { attemptId = request.AttemptId });

        return status switch
        {
            SaveAnswerStatus.Saved => Json(new { success = true, status = "saved" }),
            SaveAnswerStatus.NotFound => NotFound(new { success = false, status = "notfound", message = "Deneme bulunamadı." }),
            SaveAnswerStatus.AlreadySubmitted => Conflict(new { success = false, status = "submitted", resultUrl, message = "Sınav zaten teslim edilmiş." }),
            SaveAnswerStatus.TimeExpired => Conflict(new { success = false, status = "expired", resultUrl, message = "Sınav süresi doldu." }),
            _ => BadRequest(new { success = false, status = "invalid", message = "Geçersiz soru veya seçenek." })
        };
    }

    // POST /Sinav/Teslim/12
    [HttpPost("Sinav/Teslim/{attemptId:int}")]
    public async Task<IActionResult> Teslim(int attemptId)
    {
        var status = await _service.SubmitAsync(UserId, attemptId);
        if (status == SubmitStatus.NotFound) return NotFoundPage();

        // Bildirim (elle teslim / süre dolduğu için otomatik) sonuç sayfasında belirlenir.
        if (status == SubmitStatus.Submitted)
            TempData["JustSubmitted"] = true;
        return RedirectToAction(nameof(Sonuc), new { attemptId });
    }

    // GET /Sinav/Sonuc/12
    [HttpGet("Sinav/Sonuc/{attemptId:int}")]
    public async Task<IActionResult> Sonuc(int attemptId)
    {
        var attempt = await _service.GetOwnedAttemptAsync(UserId, attemptId);
        if (attempt is null) return NotFoundPage();
        // Teslim edilmemiş sınavın sonucu/doğru cevapları görülemez.
        if (attempt.SubmittedAt is null) return RedirectToAction(nameof(Coz), new { attemptId });

        // Elle teslimde kısa bildirim; süre dolduğu için kapananlarda sayfadaki uyarı kutusu gösterilir.
        if (TempData["JustSubmitted"] is true && !attempt.IsAutoSubmitted)
            TempData["Success"] = "Sınavınız teslim edildi.";

        return View(_mapper.Map<ExamResultViewModel>(attempt));
    }

    private IActionResult BackToDetail(int examId, string error)
    {
        TempData["Error"] = error;
        return RedirectToAction("Detay", "Sinavlar", new { id = examId });
    }

    private IActionResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("~/Views/Shared/NotFound.cshtml");
    }
}
