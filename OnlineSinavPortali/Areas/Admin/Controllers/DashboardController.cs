using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    private readonly IRepository<Category> _categories;
    private readonly IExamRepository _exams;
    private readonly IRepository<Question> _questions;
    private readonly IMapper _mapper;

    public DashboardController(
        IRepository<Category> categories,
        IExamRepository exams,
        IRepository<Question> questions,
        IMapper mapper)
    {
        _categories = categories;
        _exams = exams;
        _questions = questions;
        _mapper = mapper;
    }

    public async Task<IActionResult> Index()
    {
        // DbContext tek istekte eşzamanlı sorguyu desteklemez; sırayla çalıştırılır.
        var model = new DashboardViewModel
        {
            CategoryCount = await _categories.CountAsync(),
            ExamCount = await _exams.CountAsync(),
            ActiveExamCount = await _exams.CountAsync(e => e.IsActive),
            QuestionCount = await _questions.CountAsync(),
            RecentExams = _mapper.Map<List<ExamViewModel>>(await _exams.GetRecentAsync(5))
        };

        return View(model);
    }
}
