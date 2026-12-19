namespace OnlineSinavPortali.Models;

/// <summary>
/// Bir öğrencinin bir sınava girişi. Her öğrenci bir sınava yalnızca bir kez girer
/// ((UserId, ExamId) benzersizdir).
/// </summary>
public class ExamAttempt
{
    public int Id { get; set; }

    public string UserId { get; set; } = string.Empty;
    public AppUser? User { get; set; }

    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    public DateTime StartedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Son teslim anı (UTC): başlarken StartedAt + süre olarak hesaplanır; sınavın bitiş tarihi daha erkense o alınır.</summary>
    public DateTime Deadline { get; set; }

    /// <summary>Teslim edilmediyse null.</summary>
    public DateTime? SubmittedAt { get; set; }

    // Sonuç alanları teslimde (puanlama servisinin çıktısıyla) doldurulur.
    public int Score { get; set; }
    public int TotalPoints { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int EmptyCount { get; set; }
    public bool IsPassed { get; set; }

    /// <summary>Soru karıştırma açıksa öğrenciye gösterilen sıra: virgülle ayrılmış soru Id'leri (örn. "12,9,15"). Yenilemede sıra değişmesin diye saklanır.</summary>
    public string? QuestionOrder { get; set; }

    public ICollection<AttemptAnswer> Answers { get; set; } = new List<AttemptAnswer>();
}
