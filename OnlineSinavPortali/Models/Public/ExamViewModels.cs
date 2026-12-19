using OnlineSinavPortali.Helpers;

namespace OnlineSinavPortali.Models.Public;

/// <summary>Sınav kartı / özet bilgileri. Tarihler Türkiye saatindedir.</summary>
public class ExamCardViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? CategoryName { get; set; }
    public int DurationMinutes { get; set; }
    public int QuestionCount { get; set; }
    public int TotalPoints { get; set; }
    public int PassingScore { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public ExamStatus Status { get; set; }
}

/// <summary>Sınav detay sayfasındaki buton/bilgi durumu.</summary>
public enum ExamDetailAction
{
    LoginRequired,
    CanStart,
    AdminCannot,
    StudentsOnly,
    AlreadyEntered,
    NotYetOpen,
    Closed
}

public class ExamDetailViewModel : ExamCardViewModel
{
    public ExamDetailAction Action { get; set; }

    /// <summary>Öğrencinin bu sınavdaki denemesi (varsa): "Sonucu Gör" / "Devam Et" bağlantıları için.</summary>
    public int? AttemptId { get; set; }
    public bool AttemptSubmitted { get; set; }
}

public class ExamListViewModel
{
    public List<ExamCardViewModel> Exams { get; set; } = new();
    public List<CategoryViewModel> Categories { get; set; } = new();
    public int? CategoryId { get; set; }
    public string? Query { get; set; }
    public bool IsFiltered => CategoryId.HasValue || !string.IsNullOrWhiteSpace(Query);
}

public class HomeViewModel
{
    public int ActiveExamCount { get; set; }
    public int CategoryCount { get; set; }
    public int QuestionCount { get; set; }
    public int StudentCount { get; set; }
    public List<ExamCardViewModel> LatestExams { get; set; } = new();
}
