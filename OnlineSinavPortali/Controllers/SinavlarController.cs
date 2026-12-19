using System.Security.Claims;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Controllers;

/// <summary>Öğrencilerin gördüğü sınav listesi ve sınav detayı. (Sınava girme akışı sonraki adımdadır.)</summary>
public class SinavlarController : Controller
{
    private readonly IExamRepository _exams;
    private readonly ICategoryRepository _categories;
    private readonly IExamAttemptRepository _attempts;
    private readonly IMapper _mapper;

    public SinavlarController(IExamRepository exams, ICategoryRepository categories,
        IExamAttemptRepository attempts, IMapper mapper)
    {
        _exams = exams;
        _categories = categories;
        _attempts = attempts;
        _mapper = mapper;
    }

    // GET /Sinavlar?categoryId=1&q=ara
    public async Task<IActionResult> Index(int? categoryId, string? q)
    {
        q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();

        var model = new ExamListViewModel
        {
            CategoryId = categoryId,
            Query = q,
            Exams = _mapper.Map<List<ExamCardViewModel>>(await _exams.GetPublicAsync(categoryId, q)),
            Categories = _mapper.Map<List<CategoryViewModel>>((await _categories.GetAllAsync()).OrderBy(c => c.Name))
        };

        return View(model);
    }

    // GET /Sinavlar/Detay/5
    public async Task<IActionResult> Detay(int id)
    {
        var exam = await _exams.GetPublicByIdAsync(id);
        if (exam is null) return NotFoundPage();

        var model = _mapper.Map<ExamDetailViewModel>(exam);

        // Öğrencinin bu sınavdaki denemesi (varsa): "Sonucu Gör" / "Devam Et" bağlantısı için.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is not null && User.IsInRole(AppRoles.Ogrenci))
        {
            var attempt = await _attempts.GetByUserAndExamAsync(userId, id);
            model.AttemptId = attempt?.Id;
            model.AttemptSubmitted = attempt?.SubmittedAt is not null || (attempt is not null && attempt.Deadline <= DateTime.UtcNow);
        }

        model.Action = await DecideActionAsync(model);
        return View(model);
    }

    private async Task<ExamDetailAction> DecideActionAsync(ExamDetailViewModel exam)
    {
        if (User.IsInRole(AppRoles.Admin)) return ExamDetailAction.AdminCannot;

        if (User.Identity?.IsAuthenticated != true)
        {
            return exam.Status switch
            {
                ExamStatus.Upcoming => ExamDetailAction.NotYetOpen,
                ExamStatus.Closed => ExamDetailAction.Closed,
                _ => ExamDetailAction.LoginRequired
            };
        }

        if (exam.AttemptId is not null)
            return ExamDetailAction.AlreadyEntered;

        if (exam.Status == ExamStatus.Upcoming) return ExamDetailAction.NotYetOpen;
        if (exam.Status == ExamStatus.Closed) return ExamDetailAction.Closed;

        return User.IsInRole(AppRoles.Ogrenci) ? ExamDetailAction.CanStart : ExamDetailAction.StudentsOnly;
    }

    private IActionResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("~/Views/Shared/NotFound.cshtml");
    }
}
