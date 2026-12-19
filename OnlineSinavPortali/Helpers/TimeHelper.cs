namespace OnlineSinavPortali.Helpers;

/// <summary>
/// Tarih/saat dönüşümleri için tek yardımcı. Veritabanında tüm tarihler UTC saklanır;
/// kullanıcıya gösterilen ve kullanıcıdan alınan tarihler Türkiye saatindedir.
/// </summary>
public static class TimeHelper
{
    private static readonly TimeZoneInfo TurkeyZone = FindTurkeyZone();

    // Önce IANA adı (Linux/macOS, güncel Windows), bulunamazsa Windows adı.
    private static TimeZoneInfo FindTurkeyZone()
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); }
        catch (TimeZoneNotFoundException) { }
        catch (InvalidTimeZoneException) { }

        return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
    }

    /// <summary>Şu anki zaman, Türkiye saatiyle.</summary>
    public static DateTime NowInTurkey() => ToTurkeyTime(DateTime.UtcNow);

    /// <summary>UTC zamanı Türkiye saatine çevirir. Kind belirtilmemişse (veritabanından okunan değer) UTC kabul edilir.</summary>
    public static DateTime ToTurkeyTime(DateTime utc)
    {
        var asUtc = utc.Kind switch
        {
            DateTimeKind.Utc => utc,
            DateTimeKind.Local => utc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utc, DateTimeKind.Utc)
        };
        return TimeZoneInfo.ConvertTimeFromUtc(asUtc, TurkeyZone);
    }

    public static DateTime? ToTurkeyTime(DateTime? utc) => utc.HasValue ? ToTurkeyTime(utc.Value) : null;

    /// <summary>Türkiye saatiyle girilen zamanı UTC'ye çevirir (sonuç Kind=Utc). Kind belirtilmemişse Türkiye saati kabul edilir.</summary>
    public static DateTime ToUtc(DateTime turkeyTime)
    {
        if (turkeyTime.Kind == DateTimeKind.Utc) return turkeyTime;

        var unspecified = DateTime.SpecifyKind(turkeyTime, DateTimeKind.Unspecified);
        return DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeToUtc(unspecified, TurkeyZone), DateTimeKind.Utc);
    }

    public static DateTime? ToUtc(DateTime? turkeyTime) => turkeyTime.HasValue ? ToUtc(turkeyTime.Value) : null;
}
