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

    // Sınava girilebilecek aralık (sunucu yerel saati). İkisi de boşsa sınav her zaman açıktır.
    [Display(Name = "Başlangıç Tarihi")]
    public DateTime? StartDate { get; set; }

    [Display(Name = "Bitiş Tarihi")]
    public DateTime? EndDate { get; set; }

    // Geçme notu (yüzde): puanın toplam puana oranı bu değerin altındaysa öğrenci kalır.
    [Range(0, 100)]
    [Display(Name = "Geçme Notu (%)")]
    public int PassingScore { get; set; } = 50;

    [Display(Name = "Soruları karıştır")]
    public bool ShuffleQuestions { get; set; }

    [Display(Name = "Seçenekleri karıştır")]
    public bool ShuffleOptions { get; set; }

    public int CategoryId { get; set; }
    public Category? Category { get; set; }

    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<ExamAttempt> Attempts { get; set; } = new List<ExamAttempt>();
}
