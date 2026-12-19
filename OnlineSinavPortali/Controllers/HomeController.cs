using System.Diagnostics;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Controllers;

public class HomeController : Controller
{
    private const int LatestExamCount = 6;

    private readonly IExamRepository _exams;
    private readonly ICategoryRepository _categories;
    private readonly IRepository<Question> _questions;
    private readonly IUserRepository _users;
    private readonly IMapper _mapper;

    public HomeController(IExamRepository exams, ICategoryRepository categories,
        IRepository<Question> questions, IUserRepository users, IMapper mapper)
    {
        _exams = exams;
        _categories = categories;
        _questions = questions;
        _users = users;
        _mapper = mapper;
    }

    public async Task<IActionResult> Index()
    {
        // DbContext tek istekte eşzamanlı sorguyu desteklemez; sırayla çalıştırılır.
        var model = new HomeViewModel
        {
            ActiveExamCount = await _exams.CountPublicAsync(),
            CategoryCount = await _categories.CountAsync(),
            QuestionCount = await _questions.CountAsync(q => q.Exam!.IsActive),
            StudentCount = await _users.CountActiveInRoleAsync(AppRoles.Ogrenci),
            LatestExams = _mapper.Map<List<ExamCardViewModel>>(
                await _exams.GetLatestOpenAsync(DateTime.UtcNow, LatestExamCount))
        };

        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
