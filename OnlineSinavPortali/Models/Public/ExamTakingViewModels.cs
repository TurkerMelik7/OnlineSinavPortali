namespace OnlineSinavPortali.Models.Public;

// ---------- Çözme sayfası: doğru cevap bilgisi (IsCorrect) bu modellerde BULUNMAZ ----------

public class SolveOptionViewModel
{
    public int OptionId { get; set; }
    public string Letter { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
}

public class SolveQuestionViewModel
{
    public int QuestionId { get; set; }
    public int Number { get; set; }
    public string Text { get; set; } = string.Empty;
    public int Points { get; set; }
    public int? SelectedOptionId { get; set; }
    public List<SolveOptionViewModel> Options { get; set; } = new();
}

public class ExamSolveViewModel
{
    public int AttemptId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;

    /// <summary>Sunucudaki Deadline'a göre kalan süre (saniye). İstemci saati kullanılmaz.</summary>
    public int RemainingSeconds { get; set; }

    public int TotalQuestions { get; set; }
    public int AnsweredCount { get; set; }
    public List<SolveQuestionViewModel> Questions { get; set; } = new();
}

/// <summary>Cevap kaydı isteği (AJAX, JSON gövde). OptionId null ise cevap kaldırılır.</summary>
public class SaveAnswerRequest
{
    public int AttemptId { get; set; }
    public int QuestionId { get; set; }
    public int? OptionId { get; set; }
}

// ---------- Sonuç sayfası (teslimden sonra; doğru şıklar gösterilebilir) ----------

public enum AnswerState { Correct, Wrong, Empty }

public class ResultOptionViewModel
{
    public string Letter { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public bool IsSelected { get; set; }
    public bool IsCorrect { get; set; }
}

public class ResultQuestionViewModel
{
    public int Number { get; set; }
    public string Text { get; set; } = string.Empty;
    public int Points { get; set; }
    public AnswerState State { get; set; }
    public List<ResultOptionViewModel> Options { get; set; } = new();
}

public class ExamResultViewModel
{
    public int AttemptId { get; set; }
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public int Score { get; set; }
    public int TotalPoints { get; set; }
    public int PassingScore { get; set; }
    public bool IsPassed { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int EmptyCount { get; set; }

    /// <summary>Türkiye saatiyle.</summary>
    public DateTime StartedAt { get; set; }
    public DateTime SubmittedAt { get; set; }

    /// <summary>Süre dolduğu için otomatik teslim edildi.</summary>
    public bool IsAutoSubmitted { get; set; }
    public TimeSpan Duration { get; set; }

    public double Percentage => TotalPoints == 0 ? 0 : Math.Round(Score * 100d / TotalPoints, 2);
    public List<ResultQuestionViewModel> Questions { get; set; } = new();
}

// ---------- Sınavlarım ----------

public class MyExamItemViewModel
{
    public int AttemptId { get; set; }
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string? CategoryName { get; set; }

    /// <summary>Türkiye saatiyle.</summary>
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }

    public bool IsSubmitted { get; set; }

    /// <summary>Süre dolduğu için otomatik teslim edildi.</summary>
    public bool IsAutoSubmitted { get; set; }
    public int Score { get; set; }
    public int TotalPoints { get; set; }
    public bool IsPassed { get; set; }

    /// <summary>Devam eden denemede kalan süre (saniye); teslim edilmişse 0.</summary>
    public int RemainingSeconds { get; set; }

    public double Percentage => TotalPoints == 0 ? 0 : Math.Round(Score * 100d / TotalPoints, 2);
}

public class MyExamsViewModel
{
    public List<MyExamItemViewModel> Items { get; set; } = new();

    public int ExamCount => Items.Count;
    public int PassedCount => Items.Count(i => i.IsSubmitted && i.IsPassed);

    /// <summary>Teslim edilmiş sınavların başarı yüzdesi ortalaması.</summary>
    public double AveragePercentage
    {
        get
        {
            var submitted = Items.Where(i => i.IsSubmitted).ToList();
            return submitted.Count == 0 ? 0 : Math.Round(submitted.Average(i => i.Percentage), 1);
        }
    }
}
