using OnlineSinavPortali.Models;

namespace OnlineSinavPortali.Areas.Admin.Models;

public class DashboardViewModel
{
    public int CategoryCount { get; set; }
    public int ExamCount { get; set; }
    public int ActiveExamCount { get; set; }
    public int QuestionCount { get; set; }
    public List<ExamViewModel> RecentExams { get; set; } = new();
}
