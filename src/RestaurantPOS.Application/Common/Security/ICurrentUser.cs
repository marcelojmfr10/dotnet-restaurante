namespace RestaurantPOS.Application.Common.Security;

/// <summary>Usuario autenticado de la request actual (implementado en la capa Api).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? Id { get; }

    bool IsInRole(string role);
}
