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

    /// <summary>Bir sorunun bu denemedeki cevap kaydı (yoksa null). Güncellenebilmesi için izlenir.</summary>
    Task<AttemptAnswer?> GetAnswerAsync(int attemptId, int questionId);

    Task AddAnswerAsync(AttemptAnswer answer);

    /// <summary>Süresi dolmuş (Deadline &lt;= nowUtc) ama teslim edilmemiş denemelerin Id'leri. userId verilirse yalnızca o öğrencinin.</summary>
    Task<List<int>> GetExpiredUnsubmittedIdsAsync(DateTime nowUtc, string? userId = null);

    /// <summary>
    /// Denemeyi yalnızca HÂLÂ teslim edilmemişse teslim edilmiş olarak yazar (tek SQL: WHERE SubmittedAt IS NULL).
    /// Sonuç alanları <paramref name="attempt"/> üzerinde önceden doldurulmuş olmalıdır. Eşzamanlı ikinci teslimde false döner.
    /// </summary>
    Task<bool> TrySubmitAsync(ExamAttempt attempt);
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
        _set.Include(a => a.Exam).Include(a => a.User)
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

    public Task<AttemptAnswer?> GetAnswerAsync(int attemptId, int questionId) =>
        _context.AttemptAnswers.FirstOrDefaultAsync(a => a.AttemptId == attemptId && a.QuestionId == questionId);

    public async Task AddAnswerAsync(AttemptAnswer answer) => await _context.AttemptAnswers.AddAsync(answer);

    public Task<List<int>> GetExpiredUnsubmittedIdsAsync(DateTime nowUtc, string? userId = null) =>
        _set.AsNoTracking()
            .Where(a => a.SubmittedAt == null && a.Deadline <= nowUtc && (userId == null || a.UserId == userId))
            .Select(a => a.Id)
            .ToListAsync();

    public async Task<bool> TrySubmitAsync(ExamAttempt attempt)
    {
        var rows = await _set
            .Where(a => a.Id == attempt.Id && a.SubmittedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(a => a.SubmittedAt, attempt.SubmittedAt)
                .SetProperty(a => a.Score, attempt.Score)
                .SetProperty(a => a.TotalPoints, attempt.TotalPoints)
                .SetProperty(a => a.CorrectCount, attempt.CorrectCount)
                .SetProperty(a => a.WrongCount, attempt.WrongCount)
                .SetProperty(a => a.EmptyCount, attempt.EmptyCount)
                .SetProperty(a => a.IsPassed, attempt.IsPassed));

        if (rows > 0)
        {
            // Değerler zaten veritabanına yazıldı: izlenen nesnenin değerleri korunur ama "orijinal" sayılır,
            // böylece bir sonraki SaveChanges aynı güncellemeyi tekrar göndermez.
            var entry = _context.Entry(attempt);
            entry.OriginalValues.SetValues(entry.CurrentValues);
            _context.ChangeTracker.DetectChanges();
        }
        return rows > 0;
    }
}
