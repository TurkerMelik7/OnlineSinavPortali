using System.ComponentModel.DataAnnotations;

namespace OnlineSinavPortali.Models;

public class Category
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    [Display(Name = "Kategori Adı")]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    public ICollection<Exam> Exams { get; set; } = new List<Exam>();
}
