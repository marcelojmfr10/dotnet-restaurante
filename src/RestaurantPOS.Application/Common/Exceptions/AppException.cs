namespace RestaurantPOS.Application.Common.Exceptions;

/// <summary>
/// Error de negocio con clave de mensaje localizable (Resources/Messages*.resx).
/// La capa Api la traduce al código HTTP correspondiente.
/// </summary>
public abstract class AppException : Exception
{
    protected AppException(string messageKey, params object[] args)
        : base(messageKey)
    {
        MessageKey = messageKey;
        Args = args;
    }

    public string MessageKey { get; }

    public IReadOnlyList<object> Args { get; }
}

public sealed class NotFoundException(string messageKey = "Error.NotFound", params object[] args)
    : AppException(messageKey, args);

public sealed class ConflictException(string messageKey = "Error.Conflict", params object[] args)
    : AppException(messageKey, args);

public sealed class ForbiddenException(string messageKey = "Error.Forbidden", params object[] args)
    : AppException(messageKey, args);

public sealed class UnauthorizedException(string messageKey = "Error.Unauthorized", params object[] args)
    : AppException(messageKey, args);
