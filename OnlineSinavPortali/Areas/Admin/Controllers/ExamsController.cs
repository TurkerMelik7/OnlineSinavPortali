using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class ExamsController : AdminControllerBase
{
    private readonly IExamRepository _exams;
    private readonly ICategoryRepository _categories;
    private readonly IRepository<Question> _questions;

    public ExamsController(IExamRepository exams, ICategoryRepository categories, IRepository<Question> questions)
    {
        _exams = exams;
        _categories = categories;
        _questions = questions;
    }

    public async Task<IActionResult> Index(int? categoryId)
    {
        var exams = await _exams.GetAllWithCategoryAsync();
        if (categoryId.HasValue)
            exams = exams.Where(e => e.CategoryId == categoryId.Value).ToList();

        var list = exams.Select(e => new ExamViewModel
        {
            Id = e.Id,
            Title = e.Title,
            Description = e.Description,
            DurationMinutes = e.DurationMinutes,
            IsActive = e.IsActive,
            CategoryId = e.CategoryId,
            CategoryName = e.Category?.Name,
            QuestionCount = e.Questions.Count
        }).ToList();

        await FillCategoriesAsync(categoryId);
        ViewBag.SelectedCategoryId = categoryId;
        return View(list);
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

        await _exams.AddAsync(new Exam
        {
            Title = model.Title,
            Description = Clean(model.Description),
            DurationMinutes = model.DurationMinutes,
            IsActive = model.IsActive,
            CategoryId = model.CategoryId
        });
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
        return View(new ExamViewModel
        {
            Id = exam.Id,
            Title = exam.Title,
            Description = exam.Description,
            DurationMinutes = exam.DurationMinutes,
            IsActive = exam.IsActive,
            CategoryId = exam.CategoryId
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, ExamViewModel model)
    {
        if (id != model.Id) return MissingExam();

        var exam = await _exams.GetByIdAsync(id);
        if (exam is null) return MissingExam();

        model.Title = (model.Title ?? string.Empty).Trim();
        await ValidateCategoryAsync(model);

        if (!ModelState.IsValid)
        {
            await FillCategoriesAsync(model.CategoryId);
            return View(model);
        }

        exam.Title = model.Title;
        exam.Description = Clean(model.Description);
        exam.DurationMinutes = model.DurationMinutes;
        exam.IsActive = model.IsActive;
        exam.CategoryId = model.CategoryId;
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

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
