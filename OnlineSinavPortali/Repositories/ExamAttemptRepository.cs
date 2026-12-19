using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Repositories;

public interface IExamAttemptRepository : IRepository<ExamAttempt>
{
    /// <summary>Öğrencinin tüm denemeleri (sınav ve kategorisiyle), en yeni önce.</summary>
    Task<List<ExamAttempt>> GetByUserAsync(string userId);

    /// <summary>Öğrencinin belirli sınavdaki denemesi (yoksa null). Güncellenebilmesi için izlenir.</summary>
    Task<ExamAttempt?> GetByUserAndExamAsync(string userId, int examId);

    /// <summary>Devam eden denemeler: teslim edilmemiş ve süresi dolmamış olanlar. userId verilirse yalnızca o öğrencinin.</summary>
    Task<List<ExamAttempt>> GetInProgressAsync(DateTime nowUtc, string? userId = null);

    /// <summary>Bir sınavın tüm denemeleri (öğrencisiyle), en yüksek puan önce; teslim edilmemişler sonda.</summary>
    Task<List<ExamAttempt>> GetByExamAsync(int examId);

    /// <summary>Denemeyi cevapları, sınavı, soruları ve seçenekleriyle getirir. Güncellenebilmesi için izlenir.</summary>
    Task<ExamAttempt?> GetWithAnswersAsync(int id);

    /// <summary>Sınava herhangi bir giriş yapılmış mı?</summary>
    Task<bool> AnyForExamAsync(int examId);

    /// <summary>Sınav Id → deneme sayısı.</summary>
    Task<Dictionary<int, int>> GetCountsByExamAsync();
}

public class ExamAttemptRepository : GenericRepository<ExamAttempt>, IExamAttemptRepository
{
    public ExamAttemptRepository(ApplicationDbContext context) : base(context) { }

    public Task<List<ExamAttempt>> GetByUserAsync(string userId) =>
        _set.AsNoTracking()
            .Include(a => a.Exam).ThenInclude(e => e!.Category)
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.StartedAt)
            .ToListAsync();

    public Task<ExamAttempt?> GetByUserAndExamAsync(string userId, int examId) =>
        _set.Include(a => a.Exam)
            .FirstOrDefaultAsync(a => a.UserId == userId && a.ExamId == examId);

    public Task<List<ExamAttempt>> GetInProgressAsync(DateTime nowUtc, string? userId = null) =>
        _set.AsNoTracking()
            .Include(a => a.Exam)
            .Include(a => a.User)
            .Where(a => a.SubmittedAt == null && a.Deadline > nowUtc
                        && (userId == null || a.UserId == userId))
            .OrderBy(a => a.Deadline)
            .ToListAsync();

    public Task<List<ExamAttempt>> GetByExamAsync(int examId) =>
        _set.AsNoTracking()
            .Include(a => a.User)
            .Where(a => a.ExamId == examId)
            .OrderBy(a => a.SubmittedAt == null)
            .ThenByDescending(a => a.Score)
            .ThenBy(a => a.SubmittedAt)
            .ToListAsync();

    public Task<ExamAttempt?> GetWithAnswersAsync(int id) =>
        _set.Include(a => a.Answers)
            .Include(a => a.User)
            .Include(a => a.Exam).ThenInclude(e => e!.Questions).ThenInclude(q => q.Options)
            .AsSplitQuery()
            .FirstOrDefaultAsync(a => a.Id == id);

    public Task<bool> AnyForExamAsync(int examId) => _set.AnyAsync(a => a.ExamId == examId);

    public Task<Dictionary<int, int>> GetCountsByExamAsync() =>
        _set.GroupBy(a => a.ExamId)
            .Select(g => new { ExamId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ExamId, x => x.Count);
}
