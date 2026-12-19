using System.Globalization;
using AutoMapper;
using Microsoft.AspNetCore.Mvc;
using OnlineSinavPortali.Areas.Admin.Models;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Repositories;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Controllers;

public class ResultsController : AdminControllerBase
{
    private const int PageSize = 20;
    private const int StudentPageSize = 10; // öğrenciye göre görünümde sayfa başına öğrenci
    private static readonly CultureInfo Tr = new("tr-TR");

    private readonly IExamAttemptRepository _attempts;
    private readonly IExamAttemptService _attemptService;
    private readonly IExamRepository _exams;
    private readonly IMapper _mapper;
    private readonly TimeProvider _clock;

    public ResultsController(IExamAttemptRepository attempts, IExamAttemptService attemptService,
        IExamRepository exams, IMapper mapper, TimeProvider clock)
    {
        _attempts = attempts;
        _attemptService = attemptService;
        _exams = exams;
        _mapper = mapper;
        _clock = clock;
    }

    public async Task<IActionResult> Index(int? examId, string? q, string? status, string? view, string? sort, string? dir, int page = 1)
    {
        // Süresi dolmuş denemeler listelenmeden önce kapatılır (otomatik teslim + puanlama).
        await _attemptService.FinalizeExpiredAsync();

        var studentView = view == ResultSortKeys.StudentView;
        var sortKey = studentView ? ResultSortKeys.Started : ResultSortKeys.Normalize(sort);
        var descending = dir switch
        {
            "asc" => false,
            "desc" => true,
            _ => ResultSortKeys.DefaultDescending(sortKey)
        };

        var model = new ResultsIndexViewModel
        {
            ExamId = examId,
            Query = q,
            Status = status,
            View = studentView ? ResultSortKeys.StudentView : null,
            Sort = sortKey,
            Descending = descending,
            Exams = (await _exams.GetAllWithCategoryAsync()).OrderBy(e => e.Title).Select(e => (e.Id, e.Title)).ToList()
        };

        if (studentView)
        {
            var groups = await _attempts.SearchByStudentAsync(Criteria(examId, q, status, page, StudentPageSize));
            model.Groups = _mapper.Map<List<StudentResultGroupViewModel>>(groups.Items);
            model.Pager = new PagerViewModel(groups.Page, groups.TotalPages, groups.TotalCount, StudentPageSize);
        }
        else
        {
            var result = await _attempts.SearchAsync(Criteria(examId, q, status, page, PageSize, sortKey, descending));
            model.Items = _mapper.Map<List<AdminResultItemViewModel>>(result.Items);
            model.Pager = new PagerViewModel(result.Page, result.TotalPages, result.TotalCount, PageSize);
        }

        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        await _attemptService.FinalizeExpiredAsync();

        var attempt = await _attempts.GetWithAnswersAsync(id);
        if (attempt is null)
        {
            TempData["Error"] = "Deneme bulunamadı.";
            return RedirectToAction(nameof(Index));
        }

        return View(_mapper.Map<AdminAttemptDetailViewModel>(attempt));
    }

    // Filtrelenmiş sonuçları CSV olarak indirir (Excel/Türkçe: UTF-8 BOM, ayırıcı ";").
    public async Task<IActionResult> Export(int? examId, string? q, string? status, string? view)
    {
        await _attemptService.FinalizeExpiredAsync();

        // Seçili görünümden bağımsız olarak filtrelenmiş tüm denemeler; öğrenci görünümündeyse öğrenci adına göre sıralı.
        var sortKey = view == ResultSortKeys.StudentView ? ResultSortKeys.Student : ResultSortKeys.Started;
        var attempts = await _attempts.SearchAllAsync(Criteria(examId, q, status, 1, int.MaxValue, sortKey, sortKey == ResultSortKeys.Started));
        var items = _mapper.Map<List<AdminResultItemViewModel>>(attempts);

        var header = new[]
        {
            "Öğrenci", "Kullanıcı Adı", "E-posta", "Sınav", "Kategori", "Puan", "Toplam Puan", "Yüzde (%)",
            "Sonuç", "Doğru", "Yanlış", "Boş", "Başlama", "Teslim", "Durum"
        };

        var emails = attempts.ToDictionary(a => a.Id, a => a.User?.Email);
        var rows = attempts.Zip(items, (a, i) => (IEnumerable<string?>)new[]
        {
            i.StudentName, i.UserName, emails[a.Id], i.ExamTitle, i.CategoryName,
            i.IsSubmitted ? i.Score.ToString(Tr) : "",
            i.IsSubmitted ? i.TotalPoints.ToString(Tr) : "",
            i.IsSubmitted ? i.Percentage.ToString("0.0", Tr) : "",
            ResultLabels.Verdict(i.IsSubmitted, i.IsPassed),
            i.IsSubmitted ? a.CorrectCount.ToString(Tr) : "",
            i.IsSubmitted ? a.WrongCount.ToString(Tr) : "",
            i.IsSubmitted ? a.EmptyCount.ToString(Tr) : "",
            i.StartedAt.ToString("dd.MM.yyyy HH:mm", Tr),
            i.SubmittedAt?.ToString("dd.MM.yyyy HH:mm", Tr),
            ResultLabels.Status(i.Status)
        });

        var bytes = CsvWriter.Build(header, rows);
        var fileName = $"sinav-sonuclari-{TimeHelper.ToTurkeyTime(_clock.GetUtcNow().UtcDateTime):yyyyMMdd-HHmm}.csv";
        return File(bytes, "text/csv; charset=utf-8", fileName);
    }

    private static AttemptSearchCriteria Criteria(int? examId, string? q, string? status, int page, int pageSize,
        string sortKey = ResultSortKeys.Started, bool descending = true) =>
        new(examId, q, status switch
        {
            "devam" => AttemptStatusFilter.InProgress,
            "teslim" => AttemptStatusFilter.Submitted,
            "otomatik" => AttemptStatusFilter.AutoSubmitted,
            _ => AttemptStatusFilter.All
        }, page, pageSize, sortKey switch
        {
            ResultSortKeys.Student => AttemptSort.Student,
            ResultSortKeys.Exam => AttemptSort.Exam,
            ResultSortKeys.Score => AttemptSort.Score,
            ResultSortKeys.Submitted => AttemptSort.Submitted,
            _ => AttemptSort.Started
        }, descending);
}
