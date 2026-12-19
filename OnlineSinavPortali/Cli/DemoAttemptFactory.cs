using OnlineSinavPortali.Helpers;
using OnlineSinavPortali.Models;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Cli;

/// <summary>
/// Demo öğrenci için gerçekçi, teslim edilmiş bir deneme üretir. Puanlar <see cref="IExamScoringService"/> ile
/// hesaplanır (gerçek teslim akışıyla aynı kural), böylece istatistikler tutarlı olur. Veritabanına dokunmaz.
/// </summary>
public static class DemoAttemptFactory
{
    /// <summary>Her 7 denemeden biri "süre dolduğu için otomatik teslim edilmiş" olur.</summary>
    public static bool IsAutoSubmitted(int sequence) => sequence % 7 == 3;

    /// <summary>
    /// Sınavın tarih aralığına, öğrencinin kayıt tarihine ve son 14 güne uyan bir başlama anı bulamazsa null döner.
    /// <paramref name="exam"/> soruları ve seçenekleriyle yüklü olmalıdır.
    /// </summary>
    public static ExamAttempt? Create(Exam exam, AppUser user, DemoStudent student, int sequence,
        DateTime nowUtc, Random random, IExamScoringService scoring)
    {
        var questions = exam.Questions.OrderBy(q => q.Order).ThenBy(q => q.Id).ToList();
        if (questions.Count == 0 || questions.Any(q => q.Options.Count(o => o.IsCorrect) != 1)) return null;

        var duration = TimeSpan.FromMinutes(exam.DurationMinutes);

        // Başlama anı aralığı: son 14 gün ∩ sınavın tarih aralığı ∩ öğrencinin kayıt tarihinden sonrası.
        var earliest = nowUtc.AddDays(-14);
        var latest = nowUtc.AddHours(-2);
        if (exam.StartDate.HasValue && exam.StartDate.Value > earliest) earliest = exam.StartDate.Value;
        if (exam.EndDate.HasValue && exam.EndDate.Value - duration < latest) latest = exam.EndDate.Value - duration;
        if (user.CreatedAt.AddHours(1) > earliest) earliest = user.CreatedAt.AddHours(1);
        if (latest <= earliest) return null;

        var started = earliest.AddSeconds(Math.Floor(random.NextDouble() * (latest - earliest).TotalSeconds));
        started = DateTime.SpecifyKind(started, DateTimeKind.Utc);
        var deadline = started + duration;
        var auto = IsAutoSubmitted(sequence);

        var submitted = auto
            ? deadline                                                        // süre doldu: teslim anı = son teslim anı
            : started + TimeSpan.FromSeconds(duration.TotalSeconds * (0.4 + 0.55 * random.NextDouble()));

        // Sınava göre hafif zorluk farkı (aynı öğrenci her sınavda aynı sonucu almasın).
        var difficulty = ((exam.Title.Length % 5) - 2) * 0.04;
        var pCorrect = Math.Clamp(student.Skill + difficulty + (random.NextDouble() - 0.5) * 0.2, 0.05, 0.97);
        var answeredLimit = auto ? (int)Math.Ceiling(questions.Count * 0.6) : questions.Count; // otomatik teslimde kalan sorular boş

        var attempt = new ExamAttempt
        {
            UserId = user.Id,
            User = user,
            ExamId = exam.Id,
            Exam = exam,
            StartedAt = started,
            Deadline = DateTime.SpecifyKind(deadline, DateTimeKind.Utc),
            SubmittedAt = DateTime.SpecifyKind(submitted, DateTimeKind.Utc),
            QuestionOrder = exam.ShuffleQuestions ? AttemptLayout.ShuffleQuestionIds(questions, random) : null
        };

        var answers = new Dictionary<int, int?>();
        var presented = AttemptLayout.OrderQuestions(questions, attempt.QuestionOrder);
        for (var i = 0; i < presented.Count; i++)
        {
            var question = presented[i];
            int? selected = null;

            if (i < answeredLimit && random.NextDouble() >= 0.06) // %6 ihtimalle bilerek boş
            {
                var correct = question.Options.Single(o => o.IsCorrect);
                if (random.NextDouble() < pCorrect)
                {
                    selected = correct.Id;
                }
                else
                {
                    var wrong = question.Options.Where(o => !o.IsCorrect).ToList();
                    selected = wrong[random.Next(wrong.Count)].Id;
                }
            }

            answers[question.Id] = selected;
            if (selected is not null)
            {
                var span = (submitted - started).TotalSeconds * (i + 1) / (presented.Count + 1);
                attempt.Answers.Add(new AttemptAnswer
                {
                    QuestionId = question.Id,
                    SelectedOptionId = selected,
                    AnsweredAt = DateTime.SpecifyKind(started.AddSeconds(span), DateTimeKind.Utc)
                });
            }
        }

        var result = scoring.Score(
            questions.Select(q => new ScoringQuestion(q.Id, q.Points, q.Options.Single(o => o.IsCorrect).Id)).ToList(),
            answers, exam.PassingScore);

        attempt.Score = result.Score;
        attempt.TotalPoints = result.TotalPoints;
        attempt.CorrectCount = result.CorrectCount;
        attempt.WrongCount = result.WrongCount;
        attempt.EmptyCount = result.EmptyCount;
        attempt.IsPassed = result.IsPassed;
        return attempt;
    }
}
