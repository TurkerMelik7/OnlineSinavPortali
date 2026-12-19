using AutoMapper;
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
    private readonly IExamAttemptRepository _attempts;
    private readonly IMapper _mapper;

    public QuestionsController(IQuestionRepository questions, IExamRepository exams,
        IExamAttemptRepository attempts, IMapper mapper)
    {
        _questions = questions;
        _exams = exams;
        _attempts = attempts;
        _mapper = mapper;
    }

    private const string LockedMessage =
        "Bu sınava giriş yapıldığı için soruları ve seçenekleri değiştirilemez.";

    // examId yoksa sınav seçim ekranı, varsa o sınavın soruları listelenir.
    public async Task<IActionResult> Index(int? examId)
    {
        var model = new QuestionIndexViewModel();

        if (examId is null)
        {
            model.Exams = _mapper.Map<List<ExamViewModel>>(await _exams.GetAllWithCategoryAsync());
            return View(model);
        }

        var exam = await _exams.GetWithQuestionsAsync(examId.Value);
        if (exam is null) return MissingExam();

        model.Exam = _mapper.Map<ExamViewModel>(exam);
        model.Exam.AttemptCount = await _attempts.CountAsync(a => a.ExamId == exam.Id);
        model.Questions = _mapper.Map<List<QuestionViewModel>>(
            exam.Questions.OrderBy(q => q.Order).ThenBy(q => q.Id));
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int examId)
    {
        var exam = await _exams.GetByIdAsync(examId);
        if (exam is null) return MissingExam();
        if (await IsLockedAsync(examId)) return Locked(examId);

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
        if (await IsLockedAsync(model.ExamId)) return Locked(model.ExamId);

        model.Text = (model.Text ?? string.Empty).Trim();

        if (!ModelState.IsValid)
        {
            ViewBag.ExamTitle = exam.Title;
            PadOptions(model);
            return View(model);
        }

        // Soru alanları AutoMapper ile; seçenekler (boşları ayıklama, tek doğru cevap) elle kurulur.
        var question = _mapper.Map<Question>(model);
        question.Options = BuildOptions(model).Select(o => new Option { Text = o.Text, IsCorrect = o.IsCorrect }).ToList();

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
        if (await IsLockedAsync(question.ExamId)) return Locked(question.ExamId);

        var exam = await _exams.GetByIdAsync(question.ExamId);
        ViewBag.ExamTitle = exam?.Title;

        var model = _mapper.Map<QuestionViewModel>(question);
        PadOptions(model);
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, QuestionViewModel model)
    {
        if (id != model.Id) return MissingQuestion();

        var question = await _questions.GetWithOptionsAsync(id);
        if (question is null) return MissingQuestion();
        if (await IsLockedAsync(question.ExamId)) return Locked(question.ExamId);

        // Sınav değiştirilemez; formdan gelen değere güvenilmez.
        model.ExamId = question.ExamId;
        model.Text = (model.Text ?? string.Empty).Trim();

        if (!ModelState.IsValid)
        {
            ViewBag.ExamTitle = (await _exams.GetByIdAsync(question.ExamId))?.Title;
            PadOptions(model);
            return View(model);
        }

        _mapper.Map(model, question); // metin, puan, sıra (Id ve sınav değişmez)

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
        if (await IsLockedAsync(question.ExamId)) return Locked(question.ExamId);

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

    // Sınava giriş yapıldıysa soru/seçenek değişikliği öğrencilerin cevaplarını ve puanlarını bozar.
    private Task<bool> IsLockedAsync(int examId) => _attempts.AnyForExamAsync(examId);

    private IActionResult Locked(int examId)
    {
        TempData["Error"] = LockedMessage;
        return RedirectToAction(nameof(Index), new { examId });
    }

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
