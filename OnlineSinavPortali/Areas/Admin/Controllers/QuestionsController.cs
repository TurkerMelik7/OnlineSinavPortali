using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class QuestionsController : AdminControllerBase
{
    private readonly IQuestionRepository _questions;
    private readonly IExamRepository _exams;

    public QuestionsController(IQuestionRepository questions, IExamRepository exams)
    {
        _questions = questions;
        _exams = exams;
    }

    // examId yoksa sınav seçim ekranı, varsa o sınavın soruları listelenir.
    public async Task<IActionResult> Index(int? examId)
    {
        var model = new QuestionIndexViewModel();

        if (examId is null)
        {
            model.Exams = (await _exams.GetAllWithCategoryAsync()).Select(ToExamViewModel).ToList();
            return View(model);
        }

        var exam = await _exams.GetWithQuestionsAsync(examId.Value);
        if (exam is null) return MissingExam();

        model.Exam = ToExamViewModel(exam);
        model.Questions = exam.Questions
            .OrderBy(q => q.Order).ThenBy(q => q.Id)
            .Select(ToViewModel)
            .ToList();
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int examId)
    {
        var exam = await _exams.GetByIdAsync(examId);
        if (exam is null) return MissingExam();

        ViewBag.ExamTitle = exam.Title;
        var model = new QuestionViewModel
        {
            ExamId = examId,
            Order = await _questions.GetNextOrderAsync(examId)
        };
        PadOptions(model);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Create(QuestionViewModel model)
    {
        var exam = await _exams.GetByIdAsync(model.ExamId);
        if (exam is null) return MissingExam();

        model.Text = (model.Text ?? string.Empty).Trim();

        if (!ModelState.IsValid)
        {
            ViewBag.ExamTitle = exam.Title;
            PadOptions(model);
            return View(model);
        }

        var question = new Question
        {
            ExamId = model.ExamId,
            Text = model.Text,
            Points = model.Points,
            Order = model.Order,
            Options = BuildOptions(model).Select(o => new Option { Text = o.Text, IsCorrect = o.IsCorrect }).ToList()
        };

        await _questions.AddAsync(question);
        await _questions.SaveChangesAsync();

        TempData["Success"] = "Soru eklendi.";
        return RedirectToAction(nameof(Index), new { examId = model.ExamId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var question = await _questions.GetWithOptionsAsync(id);
        if (question is null) return MissingQuestion();

        var exam = await _exams.GetByIdAsync(question.ExamId);
        ViewBag.ExamTitle = exam?.Title;

        var model = ToViewModel(question);
        model.CorrectIndex = model.Options.FindIndex(o => o.IsCorrect);
        PadOptions(model);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, QuestionViewModel model)
    {
        if (id != model.Id) return MissingQuestion();

        var question = await _questions.GetWithOptionsAsync(id);
        if (question is null) return MissingQuestion();

        // Sınav değiştirilemez; formdan gelen değere güvenilmez.
        model.ExamId = question.ExamId;
        model.Text = (model.Text ?? string.Empty).Trim();

        if (!ModelState.IsValid)
        {
            ViewBag.ExamTitle = (await _exams.GetByIdAsync(question.ExamId))?.Title;
            PadOptions(model);
            return View(model);
        }

        question.Text = model.Text;
        question.Points = model.Points;
        question.Order = model.Order;

        try
        {
            await _questions.UpdateWithOptionsAsync(question, BuildOptions(model));
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(string.Empty, "Soru güncellenemedi. Lütfen tekrar deneyin.");
            ViewBag.ExamTitle = (await _exams.GetByIdAsync(question.ExamId))?.Title;
            PadOptions(model);
            return View(model);
        }

        TempData["Success"] = "Soru güncellendi.";
        return RedirectToAction(nameof(Index), new { examId = question.ExamId });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        var question = await _questions.GetByIdAsync(id);
        if (question is null) return MissingQuestion();

        var examId = question.ExamId;
        _questions.Remove(question); // seçenekler veritabanında CASCADE ile silinir
        await _questions.SaveChangesAsync();

        TempData["Success"] = "Soru silindi.";
        return RedirectToAction(nameof(Index), new { examId });
    }

    // Boş alanları ayıklar; doğru cevap indeksini süzülmüş listeye göre yeniden hesaplar.
    private static List<(string Text, bool IsCorrect)> BuildOptions(QuestionViewModel model)
    {
        var result = new List<(string, bool)>();
        for (var i = 0; i < model.Options.Count; i++)
        {
            var text = model.Options[i].Text;
            if (string.IsNullOrWhiteSpace(text)) continue;
            result.Add((text.Trim(), i == model.CorrectIndex));
        }
        return result;
    }

    private static void PadOptions(QuestionViewModel model)
    {
        while (model.Options.Count < QuestionViewModel.FormSlots)
            model.Options.Add(new OptionViewModel());
    }

    private static QuestionViewModel ToViewModel(Question q) => new()
    {
        Id = q.Id,
        ExamId = q.ExamId,
        Text = q.Text,
        Points = q.Points,
        Order = q.Order,
        Options = q.Options.OrderBy(o => o.Id)
            .Select(o => new OptionViewModel { Id = o.Id, Text = o.Text, IsCorrect = o.IsCorrect })
            .ToList()
    };

    private static ExamViewModel ToExamViewModel(Exam e) => new()
    {
        Id = e.Id,
        Title = e.Title,
        IsActive = e.IsActive,
        DurationMinutes = e.DurationMinutes,
        CategoryId = e.CategoryId,
        CategoryName = e.Category?.Name,
        QuestionCount = e.Questions.Count
    };

    private IActionResult MissingExam()
    {
        TempData["Error"] = "Sınav bulunamadı. Silinmiş olabilir.";
        return RedirectToAction(nameof(Index), new { examId = (int?)null });
    }

    private IActionResult MissingQuestion()
    {
        TempData["Error"] = "Soru bulunamadı. Silinmiş olabilir.";
        return RedirectToAction(nameof(Index), new { examId = (int?)null });
    }
}
