using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Controllers;

/// <summary>Öğrencinin girdiği sınavlar ve sonuçları.</summary>
[Authorize(Roles = AppRoles.Ogrenci)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class SinavlarimController : Controller
{
    private readonly IExamAttemptService _service;
    private readonly IExamAttemptRepository _attempts;
    private readonly IMapper _mapper;

    public SinavlarimController(IExamAttemptService service, IExamAttemptRepository attempts, IMapper mapper)
    {
        _service = service;
        _attempts = attempts;
        _mapper = mapper;
    }

    // GET /Sinavlarim
    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        // Süresi dolup teslim edilmemiş denemeler listeden önce otomatik puanlanır.
        await _service.FinalizeExpiredAsync(userId);

        var model = new MyExamsViewModel
        {
            Items = _mapper.Map<List<MyExamItemViewModel>>(await _attempts.GetByUserAsync(userId))
        };
        return View(model);
    }
}
