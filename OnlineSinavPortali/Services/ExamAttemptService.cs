using Microsoft.EntityFrameworkCore;
using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Repositories;

namespace OnlineSinavPortali.Services;

public enum StartAttemptStatus
{
    /// <summary>Yeni deneme oluşturuldu.</summary>
    Started,
    /// <summary>Öğrencinin bu sınavda zaten bir denemesi var (devam ediyor veya teslim edilmiş).</summary>
    AlreadyExists,
    /// <summary>Sınav yayında değil, sorusu yok veya tarih aralığı dışında.</summary>
    NotAvailable
}

public record StartAttemptResult(StartAttemptStatus Status, int? AttemptId = null, string? Message = null);

public enum SaveAnswerStatus { Saved, NotFound, AlreadySubmitted, TimeExpired, InvalidQuestion, InvalidOption }

public enum SubmitStatus { Submitted, AlreadySubmitted, NotFound }

public interface IExamAttemptService
{
    /// <summary>Öğrenci için sınav denemesi başlatır; süre sınırı (Deadline) sunucuda hesaplanır.</summary>
    Task<StartAttemptResult> StartAsync(string userId, int examId);

    /// <summary>Bir sorunun cevabını kaydeder/günceller. optionId null ise cevap kaldırılır (boş bırakma).</summary>
    Task<SaveAnswerStatus> SaveAnswerAsync(string userId, int attemptId, int questionId, int? optionId);

    /// <summary>Denemeyi puanlayıp teslim eder. İki kez teslim edilemez.</summary>
    Task<SubmitStatus> SubmitAsync(string userId, int attemptId);

    /// <summary>Süresi dolmuş ama teslim edilmemiş denemeleri otomatik puanlayıp kapatır. userId verilirse yalnızca o öğrencinin. Kapatılan sayısını döner.</summary>
    Task<int> FinalizeExpiredAsync(string? userId = null);

    /// <summary>
    /// Denemeyi (cevap, sınav, soru ve seçenekleriyle) getirir; yalnızca sahibine. Süresi dolmuşsa önce otomatik puanlar.
    /// Bulunamazsa veya başkasınınsa null.
    /// </summary>
    Task<ExamAttempt?> GetOwnedAttemptAsync(string userId, int attemptId);
}

public class ExamAttemptService : IExamAttemptService
{
    /// <summary>Son cevap kaydı için Deadline sonrası tanınan tolerans (ağ gecikmesi).</summary>
    public static readonly TimeSpan AnswerGracePeriod = TimeSpan.FromSeconds(30);

    private readonly IExamRepository _exams;
    private readonly IExamAttemptRepository _attempts;
    private readonly IQuestionRepository _questions;
    private readonly IExamScoringService _scoring;
    private readonly IExamEventNotifier _notifier;
    private readonly TimeProvider _time;
    private readonly ILogger<ExamAttemptService> _logger;

    public ExamAttemptService(IExamRepository exams, IExamAttemptRepository attempts, IQuestionRepository questions,
        IExamScoringService scoring, IExamEventNotifier notifier, TimeProvider time, ILogger<ExamAttemptService> logger)
    {
        _exams = exams;
        _attempts = attempts;
        _questions = questions;
        _scoring = scoring;
        _notifier = notifier;
        _time = time;
        _logger = logger;
    }

    private DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    // ---------- Başlatma ----------

    public async Task<StartAttemptResult> StartAsync(string userId, int examId)
    {
        var exam = await _exams.GetPublicByIdAsync(examId);
        if (exam is null)
            return new StartAttemptResult(StartAttemptStatus.NotAvailable, Message: "Sınav bulunamadı veya şu an yayında değil.");

        var existing = await _attempts.GetByUserAndExamAsync(userId, examId);
        if (existing is not null)
            return new StartAttemptResult(StartAttemptStatus.AlreadyExists, existing.Id);

        var now = UtcNow;
        switch (ExamAvailability.GetStatus(exam.StartDate, exam.EndDate, now))
        {
            case ExamStatus.Upcoming:
                return new StartAttemptResult(StartAttemptStatus.NotAvailable, Message: "Bu sınav henüz başlamadı.");
            case ExamStatus.Closed:
                return new StartAttemptResult(StartAttemptStatus.NotAvailable, Message: "Bu sınavın süresi doldu.");
        }

        // Süre sınırı: başlangıç + süre; sınavın bitiş tarihi daha erkense o.
        var deadline = now.AddMinutes(exam.DurationMinutes);
        if (exam.EndDate.HasValue && exam.EndDate.Value < deadline)
            deadline = exam.EndDate.Value;

        var attempt = new ExamAttempt
        {
            UserId = userId,
            ExamId = examId,
            StartedAt = now,
            Deadline = DateTime.SpecifyKind(deadline, DateTimeKind.Utc),
            QuestionOrder = exam.ShuffleQuestions ? AttemptLayout.ShuffleQuestionIds(exam.Questions, Random.Shared) : null
        };

        await _attempts.AddAsync(attempt);
        try
        {
            await _attempts.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Çift tıklama / eşzamanlı istek: (UserId, ExamId) benzersiz indeksi ikinci kaydı reddeder.
            _attempts.Remove(attempt); // Added durumundaki nesneyi izlemeden çıkarır
            var concurrent = await _attempts.GetByUserAndExamAsync(userId, examId);
            if (concurrent is null) throw;
            return new StartAttemptResult(StartAttemptStatus.AlreadyExists, concurrent.Id);
        }

        await NotifyAsync(async () =>
        {
            var loaded = await _attempts.GetByUserAndExamAsync(userId, examId);
            if (loaded is not null) await _notifier.ExamStartedAsync(loaded, exam.Questions.Count);
        });

        return new StartAttemptResult(StartAttemptStatus.Started, attempt.Id);
    }

    // ---------- Cevap kaydı ----------

    public async Task<SaveAnswerStatus> SaveAnswerAsync(string userId, int attemptId, int questionId, int? optionId)
    {
        var attempt = await _attempts.GetByIdAsync(attemptId);
        if (attempt is null || attempt.UserId != userId) return SaveAnswerStatus.NotFound;
        if (attempt.SubmittedAt is not null) return SaveAnswerStatus.AlreadySubmitted;

        var now = UtcNow;
        if (now > attempt.Deadline + AnswerGracePeriod)
        {
            // Süre ve tolerans bitti: deneme kapatılır, cevap kabul edilmez.
            await FinalizeAsync(attempt.Id);
            return SaveAnswerStatus.TimeExpired;
        }

        var question = await _questions.GetWithOptionsAsync(questionId);
        if (question is null || question.ExamId != attempt.ExamId) return SaveAnswerStatus.InvalidQuestion;
        if (optionId.HasValue && question.Options.All(o => o.Id != optionId.Value)) return SaveAnswerStatus.InvalidOption;

        try
        {
            await UpsertAnswerAsync(attempt.Id, questionId, optionId, now);
        }
        catch (DbUpdateException)
        {
            // İlk cevabın eşzamanlı iki isteği: benzersiz indeks ikincisini reddeder; kayıt artık var, güncelle.
            await UpsertAnswerAsync(attempt.Id, questionId, optionId, now);
        }

        // Yönetici panelindeki ilerleme çubuğu için (kısıtlama bildiricide yapılır).
        await NotifyAsync(async () =>
        {
            var (answered, total) = await _attempts.GetProgressAsync(attempt.Id);
            await _notifier.AnswerProgressAsync(attempt.Id, answered, total);
        });

        return SaveAnswerStatus.Saved;
    }

    private async Task UpsertAnswerAsync(int attemptId, int questionId, int? optionId, DateTime now)
    {
        var answer = await _attempts.GetAnswerAsync(attemptId, questionId);
        if (answer is null)
        {
            await _attempts.AddAnswerAsync(new AttemptAnswer
            {
                AttemptId = attemptId,
                QuestionId = questionId,
                SelectedOptionId = optionId,
                AnsweredAt = now
            });
        }
        else
        {
            answer.SelectedOptionId = optionId;
            answer.AnsweredAt = now;
        }
        await _attempts.SaveChangesAsync();
    }

    // ---------- Teslim ----------

    public async Task<SubmitStatus> SubmitAsync(string userId, int attemptId)
    {
        var attempt = await _attempts.GetByIdAsync(attemptId);
        if (attempt is null || attempt.UserId != userId) return SubmitStatus.NotFound;
        if (attempt.SubmittedAt is not null) return SubmitStatus.AlreadySubmitted;

        return await FinalizeAsync(attemptId) ? SubmitStatus.Submitted : SubmitStatus.AlreadySubmitted;
    }

    public async Task<int> FinalizeExpiredAsync(string? userId = null)
    {
        var ids = await _attempts.GetExpiredUnsubmittedIdsAsync(UtcNow, userId);
        var closed = 0;
        foreach (var id in ids)
        {
            if (await FinalizeAsync(id)) closed++;
        }
        return closed;
    }

    public async Task<ExamAttempt?> GetOwnedAttemptAsync(string userId, int attemptId)
    {
        var attempt = await _attempts.GetWithAnswersAsync(attemptId);
        if (attempt is null || attempt.UserId != userId) return null;

        if (attempt.SubmittedAt is null && attempt.Deadline <= UtcNow)
        {
            await FinalizeAsync(attemptId);
            attempt = await _attempts.GetWithAnswersAsync(attemptId);
        }
        return attempt;
    }

    /// <summary>Puanlar ve teslim eder. Başka biri (veya ikinci istek) önce teslim ettiyse false döner.</summary>
    private async Task<bool> FinalizeAsync(int attemptId)
    {
        var attempt = await _attempts.GetWithAnswersAsync(attemptId);
        if (attempt?.Exam is null || attempt.SubmittedAt is not null) return false;

        var questions = attempt.Exam.Questions
            .Select(q => new ScoringQuestion(q.Id, q.Points, q.Options.FirstOrDefault(o => o.IsCorrect)?.Id))
            .ToList();
        var answers = attempt.Answers.ToDictionary(a => a.QuestionId, a => a.SelectedOptionId);

        var result = _scoring.Score(questions, answers, attempt.Exam.PassingScore);

        // Teslim zamanı süre sınırını aşamaz (otomatik kapatmada Deadline kaydedilir).
        var now = UtcNow;
        attempt.SubmittedAt = DateTime.SpecifyKind(now < attempt.Deadline ? now : attempt.Deadline, DateTimeKind.Utc);
        attempt.Score = result.Score;
        attempt.TotalPoints = result.TotalPoints;
        attempt.CorrectCount = result.CorrectCount;
        attempt.WrongCount = result.WrongCount;
        attempt.EmptyCount = result.EmptyCount;
        attempt.IsPassed = result.IsPassed;

        if (!await _attempts.TrySubmitAsync(attempt)) return false;

        await NotifyAsync(() => _notifier.ExamSubmittedAsync(attempt));
        return true;
    }

    // Bildirim hatası (ör. SignalR) öğrencinin sınav akışını bozmasın.
    private async Task NotifyAsync(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { _logger.LogError(ex, "Sınav olayı bildirilemedi."); }
    }
}
