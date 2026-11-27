using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class ExamViewModel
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

    [Range(1, int.MaxValue, ErrorMessage = "Lütfen bir kategori seçiniz.")]
    [Display(Name = "Kategori")]
    public int CategoryId { get; set; }

    // Listeleme için
    public string? CategoryName { get; set; }
    public int QuestionCount { get; set; }
}
