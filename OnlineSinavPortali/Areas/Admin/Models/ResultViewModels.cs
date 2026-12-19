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
