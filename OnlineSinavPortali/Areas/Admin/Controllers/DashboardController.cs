using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    private readonly IRepository<Category> _categories;
    private readonly IExamRepository _exams;
    private readonly IRepository<Question> _questions;
    private readonly IExamAttemptRepository _attempts;
    private readonly IExamAttemptService _attemptService;
    private readonly IUserRepository _users;
    private readonly IDashboardStatsService _stats;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public DashboardController(
        IRepository<Category> categories,
        IExamRepository exams,
        IRepository<Question> questions,
        IExamAttemptRepository attempts,
        IExamAttemptService attemptService,
        IUserRepository users,
        IDashboardStatsService stats,
        IMapper mapper,
        TimeProvider clock)
    {
        _attempts = attempts;
        _attemptService = attemptService;
        _users = users;
        _stats = stats;
        _clock = clock;
        _categories = categories;
        _exams = exams;
        _questions = questions;
        _mapper = mapper;
    }

    public async Task<IActionResult> Index()
    {
        // Süresi dolmuş denemeler kapatılmadan "şu an sınavda" sayısı ve ortalamalar yanlış olur.
        await _attemptService.FinalizeExpiredAsync();

        // DbContext tek istekte eşzamanlı sorguyu desteklemez; sırayla çalıştırılır.
        var stats = await _stats.GetAsync();
        var model = new DashboardViewModel
        {
            CategoryCount = await _categories.CountAsync(),
            ExamCount = await _exams.CountAsync(),
            ActiveExamCount = await _exams.CountAsync(e => e.IsActive),
            QuestionCount = await _questions.CountAsync(),
            RecentExams = _mapper.Map<List<ExamViewModel>>(await _exams.GetRecentAsync(5)),
            StudentCount = stats.StudentCount,
            AttemptCount = stats.AttemptCount,
            InProgressStudentCount = stats.InProgressStudentCount,
            AveragePercentage = stats.AveragePercentage,
            RecentSubmissions = _mapper.Map<List<AdminResultItemViewModel>>(await _attempts.GetRecentSubmittedAsync(8)),
            RecentStudents = _mapper.Map<List<RecentStudentViewModel>>(await _users.GetRecentInRoleAsync(AppRoles.Ogrenci, 6))
        };

        return View(model);
    }
}
