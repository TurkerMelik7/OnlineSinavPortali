using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace OnlineSinavPortali.Models.Public;

/// <summary>Onay kutusunun işaretli olmasını zorunlu kılar (sunucu + istemci tarafı; adaptör wwwroot/js/validation-extras.js).</summary>
[AttributeUsage(AttributeTargets.Property)]
public class MustBeTrueAttribute : ValidationAttribute, IClientModelValidator
{
    public override bool IsValid(object? value) => value is true;

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes["data-val"] = "true";
        context.Attributes["data-val-mustbetrue"] = ErrorMessage ?? "Bu alanı işaretlemelisiniz.";
    }
}
