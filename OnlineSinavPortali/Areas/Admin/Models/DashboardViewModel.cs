using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Areas.Admin.Models;

public class DashboardViewModel
{
    public int CategoryCount { get; set; }
    public int ExamCount { get; set; }
    public int ActiveExamCount { get; set; }
    public int QuestionCount { get; set; }
    public List<ExamViewModel> RecentExams { get; set; } = new();

    // Öğrenci ve deneme istatistikleri
    public int StudentCount { get; set; }
    public int AttemptCount { get; set; }

    /// <summary>Şu an sınavda olan (teslim etmemiş, süresi dolmamış) farklı öğrenci sayısı.</summary>
    public int InProgressStudentCount { get; set; }

    /// <summary>Teslim edilmiş denemelerin başarı yüzdesi ortalaması.</summary>
    public double AveragePercentage { get; set; }

    public List<AdminResultItemViewModel> RecentSubmissions { get; set; } = new();
    public List<RecentStudentViewModel> RecentStudents { get; set; } = new();
}
