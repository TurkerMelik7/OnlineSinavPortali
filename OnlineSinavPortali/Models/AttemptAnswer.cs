namespace OnlineSinavPortali.Models;

/// <summary>Bir denemedeki tek bir sorunun cevabı. Boş bırakılan soruda SelectedOptionId null'dır.</summary>
public class AttemptAnswer
{
    public int Id { get; set; }

    public int AttemptId { get; set; }
    public ExamAttempt? Attempt { get; set; }

    public int QuestionId { get; set; }
    public Question? Question { get; set; }

    public int? SelectedOptionId { get; set; }
    public Option? SelectedOption { get; set; }

    public DateTime AnsweredAt { get; set; } = DateTime.UtcNow;
}
