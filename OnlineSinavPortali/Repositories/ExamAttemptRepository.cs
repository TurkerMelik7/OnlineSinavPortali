using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Data;
using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Repositories;

/// <summary>Sonuç listesi durum filtresi. Submitted = süre dolmadan teslim; AutoSubmitted = süre dolduğu için otomatik kapanan.</summary>
public enum AttemptStatusFilter { All, InProgress, Submitted, AutoSubmitted }

/// <summary>Sonuç listesi sıralama anahtarı. Student/Exam: ada göre; Score: başarı yüzdesine göre.</summary>
public enum AttemptSort { Started, Student, Exam, Score, Submitted }

/// <summary>
/// Yönetici sonuç araması: sınav, öğrenci (ad, kullanıcı adı, e-posta), durum ve sıralama.
/// Varsayılan sıralama: başlama zamanı, en yeni üstte.
/// </summary>
public record AttemptSearchCriteria(int? ExamId, string? Query, AttemptStatusFilter Status, int Page = 1, int PageSize = 20,
    AttemptSort Sort = AttemptSort.Started, bool Descending = true);

/// <summary>
/// Bir öğrencinin (filtrelenmiş) denemeleri ve özeti. Ortalama ve geçti/kaldı yalnızca teslim edilmiş denemelerden hesaplanır;
/// devam edenler (<see cref="InProgressCount"/>) ayrıca sayılır. <see cref="Attempts"/> en yeni önce sıralıdır.
/// </summary>
public record StudentResultGroup(
    string UserId, string FullName, string? UserName, List<ExamAttempt> Attempts)
{
    public int ExamCount => Attempts.Select(a => a.ExamId).Distinct().Count();
    public int SubmittedCount => Attempts.Count(a => a.SubmittedAt != null);
    public int InProgressCount => Attempts.Count(a => a.SubmittedAt == null);
    public int PassedCount => Attempts.Count(a => a.SubmittedAt != null && a.IsPassed);
    public int FailedCount => Attempts.Count(a => a.SubmittedAt != null && !a.IsPassed);

    public double AveragePercentage
    {
        get
        {
            var submitted = Attempts.Where(a => a.SubmittedAt != null).ToList();
            return submitted.Count == 0
                ? 0
                : Math.Round(submitted.Average(a => a.TotalPoints == 0 ? 0.0 : a.Score * 100.0 / a.TotalPoints), 1);
        }
    }
}

/// <summary>Bir sınavın teslim edilmiş denemelerinin özeti.</summary>
public record ExamAttemptSummary(int SubmittedCount, double AveragePercentage, int PassedCount)
{
    public double PassRate => SubmittedCount == 0 ? 0 : Math.Round(PassedCount * 100d / SubmittedCount, 1);
}

/// <summary>Devam eden bir deneme satırı (Canlı İzleme): öğrenci, sınav, süre ve ilerleme.</summary>
public record InProgressRow(
    int AttemptId, string UserId, string StudentName, string UserName,
    int ExamId, string ExamTitle, DateTime StartedAt, DateTime Deadline, int TotalQuestions, int Answered);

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

    // --- Yönetici: sonuçlar ve istatistikler ---

    /// <summary>Sonuç listesi (öğrenci, sınav ve kategorisiyle), en yeni önce, sayfalı.</summary>
    Task<PagedResult<ExamAttempt>> SearchAsync(AttemptSearchCriteria criteria);

    /// <summary>
    /// Aynı filtreyle sonuçları öğrenciye göre gruplar; sayfalama öğrenci (grup) bazındadır (PageSize = sayfadaki öğrenci sayısı).
    /// Öğrenciler ada göre sıralanır, her öğrencinin denemeleri en yeni önce gelir.
    /// </summary>
    Task<PagedResult<StudentResultGroup>> SearchByStudentAsync(AttemptSearchCriteria criteria);

    /// <summary>Aynı filtreyle tüm sonuçlar (CSV dışa aktarma için; sayfalama yok).</summary>
    Task<List<ExamAttempt>> SearchAllAsync(AttemptSearchCriteria criteria);

    /// <summary>Sınav Id → teslim edilmiş denemelerin özeti (ortalama yüzde, geçen sayısı).</summary>
    Task<Dictionary<int, ExamAttemptSummary>> GetSummariesByExamAsync();

    /// <summary>Bir sınavın teslim edilmiş denemeleri cevaplarıyla (istatistik için, izlenmez).</summary>
    Task<List<ExamAttempt>> GetSubmittedWithAnswersAsync(int examId);

    /// <summary>Teslim edilmiş tüm denemelerin başarı yüzdesi ortalaması (yoksa 0).</summary>
    Task<double> GetOverallAveragePercentageAsync();

    /// <summary>En son teslim edilen denemeler (öğrenci ve sınavıyla).</summary>
    Task<List<ExamAttempt>> GetRecentSubmittedAsync(int count);

    /// <summary>Devam eden (teslim edilmemiş, süresi dolmamış) denemeler ilerlemesiyle, en yeni önce.</summary>
    Task<List<InProgressRow>> GetInProgressRowsAsync(DateTime nowUtc);

    /// <summary>Denemenin cevaplanan ve toplam soru sayısı (deneme yoksa 0, 0).</summary>
    Task<(int Answered, int Total)> GetProgressAsync(int attemptId);

    /// <summary>Şu an sınavda olan (teslim edilmemiş, süresi dolmamış) farklı öğrenci sayısı.</summary>
    Task<int> CountStudentsInProgressAsync(DateTime nowUtc);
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
            .Include(a => a.Exam).ThenInclude(e => e!.Category)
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

    // ---------- Yönetici ----------

    // Yalnızca filtre (Include/sıralama yok): öğrenci grupları ve sayım için.
    private IQueryable<ExamAttempt> FilterCore(AttemptSearchCriteria c)
    {
        var query = _set.AsNoTracking().AsQueryable();

        if (c.ExamId.HasValue)
            query = query.Where(a => a.ExamId == c.ExamId.Value);

        if (!string.IsNullOrWhiteSpace(c.Query))
        {
            var term = c.Query.Trim();
            query = query.Where(a => a.User!.FullName.Contains(term)
                                     || (a.User.UserName != null && a.User.UserName.Contains(term))
                                     || (a.User.Email != null && a.User.Email.Contains(term)));
        }

        return c.Status switch
        {
            AttemptStatusFilter.InProgress => query.Where(a => a.SubmittedAt == null),
            AttemptStatusFilter.Submitted => query.Where(a => a.SubmittedAt != null && a.SubmittedAt < a.Deadline),
            AttemptStatusFilter.AutoSubmitted => query.Where(a => a.SubmittedAt != null && a.SubmittedAt >= a.Deadline),
            _ => query
        };
    }

    private IQueryable<ExamAttempt> Filter(AttemptSearchCriteria c) =>
        Sort(FilterCore(c)
            .Include(a => a.User)
            .Include(a => a.Exam).ThenInclude(e => e!.Category), c);

    // Her sıralamanın sonuna Id eklenir: sayfalar arasında kararlı sıra.
    private static IQueryable<ExamAttempt> Sort(IQueryable<ExamAttempt> q, AttemptSearchCriteria c)
    {
        var desc = c.Descending;
        return c.Sort switch
        {
            AttemptSort.Student => (desc ? q.OrderByDescending(a => a.User!.FullName) : q.OrderBy(a => a.User!.FullName))
                .ThenByDescending(a => a.StartedAt).ThenByDescending(a => a.Id),
            AttemptSort.Exam => (desc ? q.OrderByDescending(a => a.Exam!.Title) : q.OrderBy(a => a.Exam!.Title))
                .ThenByDescending(a => a.StartedAt).ThenByDescending(a => a.Id),
            AttemptSort.Score => (desc
                    ? q.OrderByDescending(a => a.TotalPoints == 0 ? 0.0 : a.Score * 100.0 / a.TotalPoints)
                    : q.OrderBy(a => a.TotalPoints == 0 ? 0.0 : a.Score * 100.0 / a.TotalPoints))
                .ThenByDescending(a => a.StartedAt).ThenByDescending(a => a.Id),
            AttemptSort.Submitted => (desc ? q.OrderByDescending(a => a.SubmittedAt) : q.OrderBy(a => a.SubmittedAt))
                .ThenByDescending(a => a.Id),
            _ => desc
                ? q.OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id)
                : q.OrderBy(a => a.StartedAt).ThenBy(a => a.Id)
        };
    }

    public async Task<PagedResult<StudentResultGroup>> SearchByStudentAsync(AttemptSearchCriteria c)
    {
        var students = FilterCore(c).Select(a => new { a.UserId, a.User!.FullName }).Distinct();
        var total = await students.CountAsync();
        var page = Math.Max(1, c.Page);

        var pageStudents = await students
            .OrderBy(s => s.FullName).ThenBy(s => s.UserId)
            .Skip((page - 1) * c.PageSize).Take(c.PageSize)
            .ToListAsync();

        var ids = pageStudents.Select(s => s.UserId).ToList();
        var attempts = await FilterCore(c)
            .Include(a => a.User)
            .Include(a => a.Exam).ThenInclude(e => e!.Category)
            .Where(a => ids.Contains(a.UserId))
            .OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id)
            .ToListAsync();

        var byUser = attempts.ToLookup(a => a.UserId);
        var groups = pageStudents
            .Select(s => new StudentResultGroup(s.UserId, s.FullName, byUser[s.UserId].First().User?.UserName, byUser[s.UserId].ToList()))
            .ToList();
        return new PagedResult<StudentResultGroup>(groups, total, page, c.PageSize);
    }

    public async Task<PagedResult<ExamAttempt>> SearchAsync(AttemptSearchCriteria c)
    {
        var query = Filter(c);
        var total = await query.CountAsync();
        var page = Math.Max(1, c.Page);
        var items = await query.Skip((page - 1) * c.PageSize).Take(c.PageSize).ToListAsync();
        return new PagedResult<ExamAttempt>(items, total, page, c.PageSize);
    }

    public Task<List<ExamAttempt>> SearchAllAsync(AttemptSearchCriteria c) => Filter(c).ToListAsync();

    public async Task<Dictionary<int, ExamAttemptSummary>> GetSummariesByExamAsync()
    {
        var rows = await _set
            .Where(a => a.SubmittedAt != null)
            .GroupBy(a => a.ExamId)
            .Select(g => new
            {
                ExamId = g.Key,
                Submitted = g.Count(),
                Average = g.Average(a => a.TotalPoints == 0 ? 0.0 : a.Score * 100.0 / a.TotalPoints),
                Passed = g.Count(a => a.IsPassed)
            })
            .ToListAsync();

        return rows.ToDictionary(r => r.ExamId, r => new ExamAttemptSummary(r.Submitted, Math.Round(r.Average, 1), r.Passed));
    }

    public Task<List<ExamAttempt>> GetSubmittedWithAnswersAsync(int examId) =>
        _set.AsNoTracking().Include(a => a.Answers)
            .Where(a => a.ExamId == examId && a.SubmittedAt != null)
            .ToListAsync();

    public async Task<double> GetOverallAveragePercentageAsync()
    {
        var average = await _set
            .Where(a => a.SubmittedAt != null && a.TotalPoints > 0)
            .Select(a => (double?)(a.Score * 100.0 / a.TotalPoints))
            .AverageAsync();
        return Math.Round(average ?? 0, 1);
    }

    public Task<List<ExamAttempt>> GetRecentSubmittedAsync(int count) =>
        _set.AsNoTracking().Include(a => a.User).Include(a => a.Exam)
            .Where(a => a.SubmittedAt != null)
            .OrderByDescending(a => a.SubmittedAt).ThenByDescending(a => a.Id)
            .Take(count)
            .ToListAsync();

    public Task<int> CountStudentsInProgressAsync(DateTime nowUtc) =>
        _set.Where(a => a.SubmittedAt == null && a.Deadline > nowUtc).Select(a => a.UserId).Distinct().CountAsync();

    public Task<List<InProgressRow>> GetInProgressRowsAsync(DateTime nowUtc) =>
        _set.AsNoTracking()
            .Where(a => a.SubmittedAt == null && a.Deadline > nowUtc)
            .OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id)
            .Select(a => new InProgressRow(
                a.Id, a.UserId, a.User!.FullName, a.User.UserName ?? string.Empty,
                a.ExamId, a.Exam!.Title, a.StartedAt, a.Deadline,
                a.Exam.Questions.Count, a.Answers.Count(x => x.SelectedOptionId != null)))
            .ToListAsync();

    public async Task<(int Answered, int Total)> GetProgressAsync(int attemptId)
    {
        var row = await _set.AsNoTracking()
            .Where(a => a.Id == attemptId)
            .Select(a => new { Total = a.Exam!.Questions.Count, Answered = a.Answers.Count(x => x.SelectedOptionId != null) })
            .FirstOrDefaultAsync();
        return row is null ? (0, 0) : (row.Answered, row.Total);
    }
}
