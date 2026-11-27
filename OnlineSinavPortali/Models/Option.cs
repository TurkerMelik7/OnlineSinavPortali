using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class Option
{
    public int Id { get; set; }

    [Required, StringLength(500)]
    [Display(Name = "Seçenek Metni")]
    public string Text { get; set; } = string.Empty;

    [Display(Name = "Doğru Cevap")]
    public bool IsCorrect { get; set; }

    public int QuestionId { get; set; }
    public Question? Question { get; set; }
}
