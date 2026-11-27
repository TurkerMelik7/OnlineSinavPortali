using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

// Şimdilik yalnızca çoktan seçmeli sorular desteklenir.
public class Question
{
    public int Id { get; set; }

    [Required, StringLength(2000)]
    [Display(Name = "Soru Metni")]
    public string Text { get; set; } = string.Empty;

    [Range(1, 100)]
    [Display(Name = "Puan")]
    public int Points { get; set; } = 1;

    [Display(Name = "Sıra")]
    public int Order { get; set; }

    public int ExamId { get; set; }
    public Exam? Exam { get; set; }

    public ICollection<Option> Options { get; set; } = new List<Option>();
}
