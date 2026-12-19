using OnlineSinavPortali.Models.Public;
using OnlineSinavPortali.Services;

namespace OnlineSinavPortali.Areas.Admin.Models;

public enum AdminAttemptStatus { InProgress, Submitted, AutoSubmitted }

public class AdminResultItemViewModel
{
    public int AttemptId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string UserId { get; set; } = string.Empty;
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int Score { get; set; }
    public int TotalPoints { get; set; }
    public bool IsPassed { get; set; }

    /// <summary>Türkiye saatiyle.</summary>
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public AdminAttemptStatus Status { get; set; }

    public bool IsSubmitted => Status != AdminAttemptStatus.InProgress;
    public double Percentage => TotalPoints == 0 ? 0 : Math.Round(Score * 100d / TotalPoints, 1);
}

public class ResultsIndexViewModel
{
    public List<AdminResultItemViewModel> Items { get; set; } = new();
    public int? ExamId { get; set; }
    public string? Query { get; set; }

    /// <summary>"devam", "teslim", "otomatik" veya boş (hepsi).</summary>
    public string? Status { get; set; }
    public List<(int Id, string Title)> Exams { get; set; } = new();
    public PagerViewModel Pager { get; set; } = new(1, 1, 0, 20);

    /// <summary>"student" = öğrenciye göre görünüm; boş = zamana göre (varsayılan).</summary>
    public string? View { get; set; }

    /// <summary>Zamana göre görünümdeki sıralama: ogrenci, sinav, puan, baslama (varsayılan), teslim.</summary>
    public string Sort { get; set; } = ResultSortKeys.Started;

    /// <summary>Sıralama yönü: true = azalan.</summary>
    public bool Descending { get; set; } = true;

    /// <summary>Öğrenciye göre görünümde sayfadaki öğrenci grupları.</summary>
    public List<StudentResultGroupViewModel> Groups { get; set; } = new();

    public bool IsStudentView => View == ResultSortKeys.StudentView;

    /// <summary>Varsayılan sıralama (en yeni başlama üstte) mi? Canlı satır ekleme yalnızca bu durumda çalışır.</summary>
    public bool IsDefaultSort => Sort == ResultSortKeys.Started && Descending;
}

/// <summary>URL'deki görünüm ve sıralama anahtarları (sort / dir / view parametreleri).</summary>
public static class ResultSortKeys
{
    public const string StudentView = "student";
    public const string Student = "ogrenci";
    public const string Exam = "sinav";
    public const string Score = "puan";
    public const string Started = "baslama";
    public const string Submitted = "teslim";

    /// <summary>Bir sütuna ilk tıklandığında kullanılan yön: ad sütunları artan, diğerleri azalan.</summary>
    public static bool DefaultDescending(string key) => key is not (Student or Exam);

    public static string Normalize(string? key) => key switch
    {
        Student or Exam or Score or Started or Submitted => key,
        _ => Started
    };
}

/// <summary>Öğrenciye göre görünümde bir öğrencinin özeti ve denemeleri (en yeni üstte).</summary>
public class StudentResultGroupViewModel
{
    public string UserId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public int ExamCount { get; set; }
    public double AveragePercentage { get; set; }
    public int PassedCount { get; set; }
    public int FailedCount { get; set; }
    public int InProgressCount { get; set; }
    public List<AdminResultItemViewModel> Items { get; set; } = new();
}

public class AdminAttemptDetailViewModel
{
    public int AttemptId { get; set; }
    public string StudentId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int PassingScore { get; set; }
    public int Score { get; set; }
    public int TotalPoints { get; set; }
    public bool IsPassed { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public AdminAttemptStatus Status { get; set; }
    public List<ResultQuestionViewModel> Questions { get; set; } = new();

    public bool IsSubmitted => Status != AdminAttemptStatus.InProgress;
    public double Percentage => TotalPoints == 0 ? 0 : Math.Round(Score * 100d / TotalPoints, 1);
    public int CorrectCount => Questions.Count(q => q.State == AnswerState.Correct);
    public int WrongCount => Questions.Count(q => q.State == AnswerState.Wrong);
    public int EmptyCount => Questions.Count(q => q.State == AnswerState.Empty);
    public TimeSpan? Duration => SubmittedAt.HasValue ? SubmittedAt.Value - StartedAt : null;
}

public class ExamStatsViewModel
{
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public string? CategoryName { get; set; }
    public int PassingScore { get; set; }
    public int QuestionCount { get; set; }
    public int InProgressCount { get; set; }
    public ExamStatistics Stats { get; set; } = null!;
}

public class RecentStudentViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;

    /// <summary>Türkiye saatiyle.</summary>
    public DateTime CreatedAt { get; set; }
}
