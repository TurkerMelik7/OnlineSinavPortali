namespace OnlineSinavPortali.Helpers;

public enum ExamStatus
{
    /// <summary>Şu an girilebilir.</summary>
    Open,
    /// <summary>Başlangıç tarihi henüz gelmedi.</summary>
    Upcoming,
    /// <summary>Bitiş tarihi geçti.</summary>
    Closed
}

/// <summary>Sınavın tarih aralığına göre durumu. Tarihler UTC'dir; ikisi de boşsa sınav her zaman açıktır.</summary>
public static class ExamAvailability
{
    public static ExamStatus GetStatus(DateTime? startDateUtc, DateTime? endDateUtc, DateTime nowUtc)
    {
        if (startDateUtc.HasValue && startDateUtc.Value > nowUtc) return ExamStatus.Upcoming;
        if (endDateUtc.HasValue && endDateUtc.Value <= nowUtc) return ExamStatus.Closed;
        return ExamStatus.Open;
    }
}
