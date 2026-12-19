namespace OnlineSinavPortali.Areas.Admin.Models;

/// <summary>Canlı İzleme: şu an devam eden bir deneme. Zamanlar Türkiye saatindedir.</summary>
public class LiveAttemptViewModel
{
    public int AttemptId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string StudentName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public int ExamId { get; set; }
    public string ExamTitle { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public DateTime Deadline { get; set; }

    /// <summary>Sunucu saatine göre kalan süre (saniye). İstemci bunu kendi monotonik sayacıyla geri sayar.</summary>
    public int RemainingSeconds { get; set; }
    public int TotalQuestions { get; set; }
    public int Answered { get; set; }
}
