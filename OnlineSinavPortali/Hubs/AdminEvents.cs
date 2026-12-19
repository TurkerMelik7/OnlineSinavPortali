namespace OnlineSinavPortali.Hubs;

// Yönetici paneline SignalR ile gönderilen olayların yükleri (payload). JSON'da alan adları camelCase olur.
// Zaman alanları Türkiye saatindedir (saat dilimi eki olmadan, ekranda olduğu gibi gösterilir).

/// <summary>İstemci olay adları (admin-live.js ile aynı).</summary>
public static class AdminEventNames
{
    public const string StudentRegistered = "StudentRegistered";
    public const string ExamStarted = "ExamStarted";
    public const string AnswerProgress = "AnswerProgress";
    public const string ExamSubmitted = "ExamSubmitted";
    public const string StatsChanged = "StatsChanged";
}

public record StudentRegisteredEvent(string UserId, string FullName, string UserName, DateTime At);

public record ExamStartedEvent(
    int AttemptId, string UserId, string StudentName, string UserName,
    int ExamId, string ExamTitle,
    DateTime StartedAt, DateTime Deadline,
    int RemainingSeconds, int TotalQuestions, int Answered);

public record AnswerProgressEvent(int AttemptId, int Answered, int Total);

public record ExamSubmittedEvent(
    int AttemptId, string UserId, string StudentName, string UserName,
    int ExamId, string ExamTitle, string? CategoryName,
    int Score, int TotalPoints, double Percentage, bool IsPassed, bool IsAutoSubmitted,
    DateTime StartedAt, DateTime SubmittedAt);
