namespace OnlineSinavPortali.Services;

public record StatQuestion(int QuestionId, int Number, string Text, int Points, int? CorrectOptionId);

/// <summary>Teslim edilmiş bir deneme: puanı ve soru Id → seçilen seçenek Id'si.</summary>
public record StatAttempt(int Score, int TotalPoints, bool IsPassed, IReadOnlyDictionary<int, int?> Answers);

public record QuestionStat(StatQuestion Question, int Correct, int Wrong, int Empty, int Total)
{
    public double CorrectPercent => Percent(Correct);
    public double WrongPercent => Percent(Wrong);
    public double EmptyPercent => Percent(Empty);

    /// <summary>En çok yanlış yapılan sorulardan biri (yanlış oranı en yüksek 3 soru, yanlış &gt; 0).</summary>
    public bool IsHardest { get; init; }

    private double Percent(int n) => Total == 0 ? 0 : Math.Round(n * 100d / Total, 1);
}

public record DistributionBucket(string Label, int Count, double Percent);

public record ExamStatistics(
    int ParticipantCount,
    double AveragePercentage,
    double HighestPercentage,
    double LowestPercentage,
    double PassRate,
    IReadOnlyList<DistributionBucket> Distribution,
    IReadOnlyList<QuestionStat> Questions);

/// <summary>Veritabanından bağımsız sınav istatistikleri (test edilebilir).</summary>
public static class ExamStatisticsCalculator
{
    /// <summary>Sınavın soruları (sıra numarasıyla) ve doğru seçenekleri. Sorular ve seçenekler yüklü olmalıdır.</summary>
    public static List<StatQuestion> QuestionsOf(Models.Exam exam) =>
        exam.Questions.OrderBy(q => q.Order).ThenBy(q => q.Id)
            .Select((q, i) => new StatQuestion(q.Id, i + 1, q.Text, q.Points, q.Options.FirstOrDefault(o => o.IsCorrect)?.Id))
            .ToList();

    /// <summary>Teslim edilmiş denemeleri istatistik girdisine çevirir (cevapları yüklü olmalıdır).</summary>
    public static List<StatAttempt> AttemptsOf(IEnumerable<Models.ExamAttempt> attempts) =>
        attempts.Select(a => new StatAttempt(a.Score, a.TotalPoints, a.IsPassed,
            a.Answers.ToDictionary(x => x.QuestionId, x => x.SelectedOptionId))).ToList();

    private static readonly string[] BucketLabels = { "0–20", "21–40", "41–60", "61–80", "81–100" };

    public static ExamStatistics Calculate(IReadOnlyList<StatQuestion> questions, IReadOnlyList<StatAttempt> attempts)
    {
        var percentages = attempts.Select(a => Percentage(a.Score, a.TotalPoints)).ToList();

        var counts = new int[BucketLabels.Length];
        foreach (var p in percentages) counts[BucketIndex(p)]++;

        var distribution = BucketLabels
            .Select((label, i) => new DistributionBucket(label, counts[i],
                attempts.Count == 0 ? 0 : Math.Round(counts[i] * 100d / attempts.Count, 1)))
            .ToList();

        var questionStats = questions.OrderBy(q => q.Number).Select(q =>
        {
            int correct = 0, wrong = 0;
            foreach (var attempt in attempts)
            {
                if (!attempt.Answers.TryGetValue(q.QuestionId, out var selected) || selected is null) continue;
                if (q.CorrectOptionId is not null && selected == q.CorrectOptionId) correct++;
                else wrong++;
            }
            return new QuestionStat(q, correct, wrong, attempts.Count - correct - wrong, attempts.Count);
        }).ToList();

        // En çok yanlış yapılan 3 soru (yanlış oranına göre; hiç yanlış yoksa vurgulanmaz).
        var hardest = questionStats.Where(s => s.Wrong > 0)
            .OrderByDescending(s => s.Wrong).ThenBy(s => s.Question.Number)
            .Take(3).Select(s => s.Question.QuestionId).ToHashSet();
        questionStats = questionStats.Select(s => s with { IsHardest = hardest.Contains(s.Question.QuestionId) }).ToList();

        return new ExamStatistics(
            attempts.Count,
            attempts.Count == 0 ? 0 : Math.Round(percentages.Average(), 1),
            attempts.Count == 0 ? 0 : Math.Round(percentages.Max(), 1),
            attempts.Count == 0 ? 0 : Math.Round(percentages.Min(), 1),
            attempts.Count == 0 ? 0 : Math.Round(attempts.Count(a => a.IsPassed) * 100d / attempts.Count, 1),
            distribution,
            questionStats);
    }

    public static double Percentage(int score, int total) => total == 0 ? 0 : score * 100d / total;

    // 0–20, 21–40, 41–60, 61–80, 81–100 (üst sınır dahil; 20,5 → 21–40 aralığı).
    public static int BucketIndex(double percentage) =>
        percentage <= 20 ? 0 : percentage <= 40 ? 1 : percentage <= 60 ? 2 : percentage <= 80 ? 3 : 4;
}
