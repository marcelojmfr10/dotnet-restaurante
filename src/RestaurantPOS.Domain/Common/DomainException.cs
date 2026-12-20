namespace RestaurantPOS.Domain.Common;

/// <summary>
/// Regla de negocio violada. Lleva una clave de mensaje localizable (Messages*.resx);
/// la capa Api la responde como 409 Conflict.
/// </summary>
public sealed class DomainException : Exception
{
    public DomainException(string messageKey, params object[] args)
        : base(messageKey)
    {
        MessageKey = messageKey;
        Args = args;
    }

    public string MessageKey { get; }

    public IReadOnlyList<object> Args { get; }
}
