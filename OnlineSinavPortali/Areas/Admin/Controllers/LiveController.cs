using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

/// <summary>Canlı İzleme: şu an sınavda olan öğrenciler. Sonraki değişiklikler SignalR ile gelir.</summary>
public class LiveController : AdminControllerBase
{
    private readonly IExamAttemptRepository _attempts;
    private readonly IExamAttemptService _attemptService;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public LiveController(IExamAttemptRepository attempts, IExamAttemptService attemptService, IMapper mapper, TimeProvider clock)
    {
        _attempts = attempts;
        _attemptService = attemptService;
        _mapper = mapper;
        _clock = clock;
    }

    public async Task<IActionResult> Index() => View(await LoadAsync());

    // Bağlantı koptuktan sonra (kaçırılan olaylar) ve süresi biten denemeler için istemcinin listeyi yenilemesi.
    [HttpGet]
    public async Task<IActionResult> Data() => Json(await LoadAsync());

    private async Task<List<LiveAttemptViewModel>> LoadAsync()
    {
        // Süresi dolmuş denemeler kapatılır (teslim bildirimi yayınlanır); listede yalnızca gerçekten devam edenler kalır.
        await _attemptService.FinalizeExpiredAsync();
        var rows = await _attempts.GetInProgressRowsAsync(_clock.GetUtcNow().UtcDateTime);
        return _mapper.Map<List<LiveAttemptViewModel>>(rows);
    }
}
