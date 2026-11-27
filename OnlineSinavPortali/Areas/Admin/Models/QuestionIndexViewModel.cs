using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Areas.Admin.Models;

public class QuestionIndexViewModel
{
    /// <summary>Seçili sınav; null ise sınav seçim ekranı gösterilir.</summary>
    public ExamViewModel? Exam { get; set; }

    public List<QuestionViewModel> Questions { get; set; } = new();

    /// <summary>Sınav seçim listesi (Exam == null iken).</summary>
    public List<ExamViewModel> Exams { get; set; } = new();

    public int TotalPoints => Questions.Sum(q => q.Points);
}
