using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class Exam
{
    public int Id { get; set; }

    [Required, StringLength(150)]
    [Display(Name = "Sınav Başlığı")]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Range(1, 600)]
    [Display(Name = "Süre (dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public ICollection<Question> Questions { get; set; } = new List<Question>();
}
