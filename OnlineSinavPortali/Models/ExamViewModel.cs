using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class ExamViewModel : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Sınav başlığı zorunludur.")]
    [StringLength(150, ErrorMessage = "Başlık en fazla 150 karakter olabilir.")]
    [Display(Name = "Sınav Başlığı")]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Açıklama en fazla 1000 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    [Range(1, 600, ErrorMessage = "Süre 1 ile 600 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (dakika)")]
    public int DurationMinutes { get; set; } = 30;

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    // Tarihler ViewModel'de Türkiye saatindedir; entity'ye UTC olarak aktarılır (bkz. MappingProfile).
    [Display(Name = "Başlangıç Tarihi (Türkiye saati)")]
    public DateTime? StartDate { get; set; }

    [Display(Name = "Bitiş Tarihi (Türkiye saati)")]
    public DateTime? EndDate { get; set; }

    [Range(0, 100, ErrorMessage = "Geçme notu 0 ile 100 arasında olmalıdır.")]
    [Display(Name = "Geçme Notu (%)")]
    public int PassingScore { get; set; } = 50;

    [Display(Name = "Soruları karıştır")]
    public bool ShuffleQuestions { get; set; }

    [Display(Name = "Seçenekleri karıştır")]
    public bool ShuffleOptions { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir kategori seçiniz.")]
    [Display(Name = "Kategori")]
    public int CategoryId { get; set; }

    // Listeleme için
    /// <summary>Eklenme zamanı, Türkiye saatiyle.</summary>
    public DateTime CreatedAt { get; set; }
    public string? CategoryName { get; set; }
    public int QuestionCount { get; set; }

    /// <summary>Sınava yapılmış giriş (deneme) sayısı; sınav silme ve soru düzenleme korumaları için.</summary>
    public int AttemptCount { get; set; }

    // Sınav listesi istatistikleri (teslim edilmiş denemelerden; denetleyici doldurur)
    public int SubmittedCount { get; set; }
    public double AveragePercentage { get; set; }
    public double PassRate { get; set; }
    public bool HasAttempts => AttemptCount > 0;

    // Sınav yalnızca başlangıç-bitiş aralığında girilebilir; bitiş başlangıçtan sonra olmalıdır.
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate.HasValue && EndDate.HasValue && EndDate.Value <= StartDate.Value)
            yield return new ValidationResult("Bitiş tarihi başlangıç tarihinden sonra olmalıdır.", new[] { nameof(EndDate) });
    }
}
