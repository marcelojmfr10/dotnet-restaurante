using FluentValidation;

namespace RestaurantPOS.Web.Components;

/// <summary>Errores por campo de un formulario, con los mismos validadores que usa la API.</summary>
public sealed class FormErrors
{
    private Dictionary<string, string> _errors = [];

    public string? this[string field] => _errors.GetValueOrDefault(field);

    public bool Has(string field) => _errors.ContainsKey(field);

    public bool Validate<T>(IValidator<T> validator, T request)
    {
        _errors = validator.Validate(request).Errors
            .GroupBy(e => e.PropertyName)
            .ToDictionary(g => g.Key, g => g.First().ErrorMessage);
        return _errors.Count == 0;
    }
}
