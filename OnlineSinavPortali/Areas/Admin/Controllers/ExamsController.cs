using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class ExamsController : AdminControllerBase
{
    private readonly IExamRepository _exams;
    private readonly ICategoryRepository _categories;
    private readonly IRepository<Question> _questions;
    private readonly IExamAttemptRepository _attempts;
    private readonly IExamAttemptService _attemptService;
    private readonly IMapper _mapper;

    public ExamsController(IExamRepository exams, ICategoryRepository categories, IRepository<Question> questions,
        IExamAttemptRepository attempts, IExamAttemptService attemptService, IMapper mapper)
    {
        _attemptService = attemptService;
        _exams = exams;
        _categories = categories;
        _questions = questions;
        _attempts = attempts;
        _mapper = mapper;
    }

    public async Task<IActionResult> Index(int? categoryId)
    {
        // Süresi dolmuş denemeler kapatılmadan istatistikler eksik kalır.
        await _attemptService.FinalizeExpiredAsync();

        var exams = await _exams.GetAllWithCategoryAsync();
        if (categoryId.HasValue)
            exams = exams.Where(e => e.CategoryId == categoryId.Value).ToList();

        var list = _mapper.Map<List<ExamViewModel>>(exams);

        // Girişi (denemesi) olan sınavlar silinemez; listede göstermek için sayıları doldur.
        var attemptCounts = await _attempts.GetCountsByExamAsync();
        var summaries = await _attempts.GetSummariesByExamAsync();
        foreach (var item in list)
        {
            item.AttemptCount = attemptCounts.GetValueOrDefault(item.Id);
            if (summaries.TryGetValue(item.Id, out var summary))
            {
                item.SubmittedCount = summary.SubmittedCount;
                item.AveragePercentage = summary.AveragePercentage;
                item.PassRate = summary.PassRate;
            }
        }

        await FillCategoriesAsync(categoryId);
        ViewBag.SelectedCategoryId = categoryId;
        return View(list);
    }

    // Sınav istatistikleri: katılım, ortalama, dağılım ve soru bazlı analiz
    public async Task<IActionResult> Stats(int id)
    {
        await _attemptService.FinalizeExpiredAsync();

        var exam = await _exams.GetWithQuestionsAsync(id);
        if (exam is null) return MissingExam();

        var submitted = await _attempts.GetSubmittedWithAnswersAsync(id);

        return View(new ExamStatsViewModel
        {
            ExamId = exam.Id,
            ExamTitle = exam.Title,
            CategoryName = exam.Category?.Name,
            PassingScore = exam.PassingScore,
            QuestionCount = exam.Questions.Count,
            InProgressCount = await _attempts.CountAsync(a => a.ExamId == id && a.SubmittedAt == null),
            Stats = ExamStatisticsCalculator.Calculate(ExamStatisticsCalculator.QuestionsOf(exam), ExamStatisticsCalculator.AttemptsOf(submitted))
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        if (await _categories.CountAsync() == 0)
        {
            TempData["Error"] = "Sınav oluşturmak için önce en az bir kategori eklemelisiniz.";
            return RedirectToAction("Create", "Categories");
        }

        await FillCategoriesAsync();
        return View(new ExamViewModel());
    }

    [HttpPost]
    public async Task<IActionResult> Create(ExamViewModel model)
    {
        model.Title = (model.Title ?? string.Empty).Trim();
        await ValidateCategoryAsync(model);

        if (!ModelState.IsValid)
        {
            await FillCategoriesAsync(model.CategoryId);
            return View(model);
        }

        await _exams.AddAsync(_mapper.Map<Exam>(model));
        await _exams.SaveChangesAsync();

        TempData["Success"] = $"“{model.Title}” sınavı oluşturuldu. Şimdi sorularını ekleyebilirsiniz.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var exam = await _exams.GetByIdAsync(id);
        if (exam is null) return MissingExam();

        await FillCategoriesAsync(exam.CategoryId);
        var model = _mapper.Map<ExamViewModel>(exam);
        model.AttemptCount = await _attempts.CountAsync(a => a.ExamId == id);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, ExamViewModel model)
    {
        if (id != model.Id) return MissingExam();

        var exam = await _exams.GetByIdAsync(id);
        if (exam is null) return MissingExam();

        model.Title = (model.Title ?? string.Empty).Trim();
        model.AttemptCount = await _attempts.CountAsync(a => a.ExamId == id);
        await ValidateCategoryAsync(model);

        // Girişi olan sınavın geçme notu değişirse öğrencilerin geçti/kaldı durumu tutarsız kalır.
        if (model.HasAttempts && model.PassingScore != exam.PassingScore)
        {
            ModelState.Remove(nameof(model.PassingScore));
            model.PassingScore = exam.PassingScore;
            ModelState.AddModelError(nameof(model.PassingScore),
                "Bu sınava giriş yapıldığı için geçme notu değiştirilemez.");
        }

        if (!ModelState.IsValid)
        {
            await FillCategoriesAsync(model.CategoryId);
            return View(model);
        }

        _mapper.Map(model, exam);
        await _exams.SaveChangesAsync();

        TempData["Success"] = $"“{exam.Title}” sınavı güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ToggleActive(int id, int? categoryId)
    {
        // fetch ile gelen istekler bu başlığı taşır; JSON yanıt verilir. JavaScript kapalıysa form normal çalışır.
        var isAjax = Request.Headers.XRequestedWith == "XMLHttpRequest";

        var exam = await _exams.GetByIdAsync(id);
        if (exam is null)
        {
            if (isAjax)
                return NotFound(new { success = false, message = "Sınav bulunamadı. Silinmiş olabilir." });
            return MissingExam();
        }

        exam.IsActive = !exam.IsActive;
        await _exams.SaveChangesAsync();

        var message = exam.IsActive
            ? $"“{exam.Title}” sınavı aktif yapıldı."
            : $"“{exam.Title}” sınavı pasif yapıldı.";

        if (isAjax)
            return Json(new { success = true, isActive = exam.IsActive, message });

        TempData["Success"] = message;
        return RedirectToAction(nameof(Index), new { categoryId });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var exam = await _exams.GetByIdAsync(id);
        if (exam is null) return MissingExam();

        // Girişi yapılmış sınav silinirse öğrencilerin sonuçları kaybolur; silmek yerine pasife alınmalı.
        if (await _attempts.AnyForExamAsync(id))
        {
            TempData["Error"] = "Bu sınava giriş yapılmış. Silmek yerine pasife alabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        var questionCount = await _questions.CountAsync(q => q.ExamId == id);

        _exams.Remove(exam);
        try
        {
            await _exams.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Sınav silinemedi. Lütfen tekrar deneyin.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = questionCount > 0
            ? $"“{exam.Title}” sınavı ve {questionCount} sorusu silindi."
            : $"“{exam.Title}” sınavı silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateCategoryAsync(ExamViewModel model)
    {
        if (model.CategoryId > 0 && await _categories.GetByIdAsync(model.CategoryId) is null)
            ModelState.AddModelError(nameof(model.CategoryId), "Seçilen kategori bulunamadı.");
    }

    private async Task FillCategoriesAsync(int? selected = null)
    {
        var categories = (await _categories.GetAllAsync()).OrderBy(c => c.Name).ToList();
        ViewBag.Categories = new SelectList(categories, nameof(Category.Id), nameof(Category.Name), selected);
    }

    private IActionResult MissingExam()
    {
        TempData["Error"] = "Sınav bulunamadı. Silinmiş olabilir.";
        return RedirectToAction(nameof(Index));
    }
}
