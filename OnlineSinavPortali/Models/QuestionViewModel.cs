using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class QuestionViewModel : IValidatableObject
{
    public const int MinOptions = 2;
    public const int FormSlots = 5; // Formda gösterilen seçenek alanı sayısı

    public int Id { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Sınav seçimi zorunludur.")]
    public int ExamId { get; set; }

    [Required(ErrorMessage = "Soru metni zorunludur.")]
    [StringLength(2000, ErrorMessage = "Soru metni en fazla 2000 karakter olabilir.")]
    [Display(Name = "Soru Metni")]
    public string Text { get; set; } = string.Empty;

    [Range(1, 100, ErrorMessage = "Puan 1 ile 100 arasında olmalıdır.")]
    [Display(Name = "Puan")]
    public int Points { get; set; } = 1;

    [Range(1, 10000, ErrorMessage = "Sıra 1 ile 10000 arasında olmalıdır.")]
    [Display(Name = "Sıra")]
    public int Order { get; set; } = 1;

    public List<OptionViewModel> Options { get; set; } = new();

    /// <summary>Doğru cevabın seçenek listesindeki sırası (radyo düğmesi: tek seçim = tek doğru cevap).</summary>
    public int CorrectIndex { get; set; } = -1;

    // Çoktan seçmeli kural: en az 2 dolu seçenek, tekrar yok, tam olarak 1 doğru cevap (dolu bir seçenek).
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var filled = Options
            .Select((o, i) => (o.Text, Index: i))
            .Where(x => !string.IsNullOrWhiteSpace(x.Text))
            .ToList();

        if (filled.Count < MinOptions)
            yield return new ValidationResult($"Bir soruda en az {MinOptions} seçenek bulunmalıdır.", new[] { nameof(Options) });

        if (filled.Select(x => x.Text!.Trim().ToLowerInvariant()).Distinct().Count() != filled.Count)
            yield return new ValidationResult("Seçenekler birbirinin aynısı olamaz.", new[] { nameof(Options) });

        if (!filled.Any(x => x.Index == CorrectIndex))
            yield return new ValidationResult("Doğru cevabı işaretleyiniz (doğru cevap dolu bir seçenek olmalıdır).", new[] { nameof(CorrectIndex) });
    }
}

public class OptionViewModel
{
    public int Id { get; set; }

    [StringLength(500, ErrorMessage = "Seçenek en fazla 500 karakter olabilir.")]
    [Display(Name = "Seçenek")]
    public string? Text { get; set; }

    // Listeleme için (formda radyo düğmesi CorrectIndex'i belirler)
    public bool IsCorrect { get; set; }
}
