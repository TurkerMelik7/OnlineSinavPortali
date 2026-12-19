using OnlineSinavPortali.Data;

namespace OnlineSinavPortali.Helpers;

/// <summary>
/// Rol adlarının arayüzde görünen Türkçe karşılıkları. Kodda ve veritabanında rol adları "Admin" ve "Ogrenci"
/// olarak kalır (yetkilendirme bunlara bağlıdır); ekranda her yerde bu yardımcıyla gösterilir.
/// Sonradan eklenen özel roller olduğu gibi görünür.
/// </summary>
public static class RoleDisplay
{
    public static string Name(string? role) => role switch
    {
        AppRoles.Admin => "Yönetici",
        AppRoles.Ogrenci => "Öğrenci",
        null => string.Empty,
        _ => role
    };
}
