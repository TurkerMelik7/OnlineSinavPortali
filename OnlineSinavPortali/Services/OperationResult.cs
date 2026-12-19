namespace OnlineSinavPortali.Services;

/// <summary>Yönetim işlemlerinin sonucu: başarılı mı, değilse Türkçe hata mesajları.</summary>
public record OperationResult(bool Succeeded, IReadOnlyList<string> Errors, bool NotFound = false)
{
    public static readonly OperationResult Ok = new(true, Array.Empty<string>());

    public static OperationResult Fail(params string[] errors) => new(false, errors);

    public static OperationResult Missing(string message) => new(false, new[] { message }, true);

    public string FirstError => Errors.FirstOrDefault() ?? string.Empty;
}
