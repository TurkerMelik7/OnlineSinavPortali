namespace OnlineSinavPortali.Areas.Admin.Models;

/// <summary>Sonuç durumlarının Türkçe etiketleri (ekranda ve CSV'de ortak).</summary>
public static class ResultLabels
{
    public static string Status(AdminAttemptStatus status) => status switch
    {
        AdminAttemptStatus.InProgress => "Devam ediyor",
        AdminAttemptStatus.AutoSubmitted => "Süre doldu (otomatik teslim)",
        _ => "Teslim edildi"
    };

    /// <summary>Teslim edilmemiş denemede sonuç yoktur (boş döner).</summary>
    public static string Verdict(bool isSubmitted, bool isPassed) =>
        !isSubmitted ? string.Empty : isPassed ? "Geçti" : "Kaldı";
}
