namespace OnlineSinavPortali.Services;

/// <summary>Puanlamaya giren bir soru: puanı ve doğru seçeneğinin Id'si (doğru seçeneği yoksa null).</summary>
public record ScoringQuestion(int QuestionId, int Points, int? CorrectOptionId);

public record ExamScoreResult(
    int CorrectCount,
    int WrongCount,
    int EmptyCount,
    int Score,
    int TotalPoints,
    double Percentage,
    bool IsPassed);

public interface IExamScoringService
{
    /// <summary>
    /// Cevapları puanlar. <paramref name="answers"/>: soru Id → seçilen seçenek Id'si;
    /// listede olmayan veya değeri null olan soru "boş" sayılır.
    /// </summary>
    ExamScoreResult Score(IReadOnlyCollection<ScoringQuestion> questions,
        IReadOnlyDictionary<int, int?> answers, int passingScore);
}

/// <summary>
/// Veritabanından bağımsız, saf puanlama mantığı.
/// - Doğru cevap soru puanını kazandırır; yanlış ve boş cevap puan getirmez (eksi puan yok).
/// - Toplam puan, sınavdaki tüm soruların puan toplamıdır.
/// - Geçme: yüzde &gt;= geçme notu (tam sınırda geçer). Sorusu olmayan (toplam puanı 0) sınav geçilmiş sayılmaz.
/// </summary>
public class ExamScoringService : IExamScoringService
{
    public ExamScoreResult Score(IReadOnlyCollection<ScoringQuestion> questions,
        IReadOnlyDictionary<int, int?> answers, int passingScore)
    {
        int correct = 0, wrong = 0, empty = 0, score = 0, total = 0;

        foreach (var q in questions)
        {
            total += q.Points;

            if (!answers.TryGetValue(q.QuestionId, out var selected) || selected is null)
            {
                empty++;
            }
            else if (q.CorrectOptionId is not null && selected == q.CorrectOptionId)
            {
                correct++;
                score += q.Points;
            }
            else
            {
                wrong++;
            }
        }

        var percentage = total == 0 ? 0d : Math.Round(score * 100d / total, 2);
        // Karşılaştırma tamsayı ile yapılır; kayan nokta yuvarlama hatası sınırı bozmasın.
        var passed = total > 0 && (long)score * 100 >= (long)passingScore * total;

        return new ExamScoreResult(correct, wrong, empty, score, total, percentage, passed);
    }
}
