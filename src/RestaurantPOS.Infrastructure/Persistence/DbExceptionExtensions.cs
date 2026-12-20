using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace RestaurantPOS.Infrastructure.Persistence;

internal static class DbExceptionExtensions
{
    /// <summary>Violación de índice/clave única de PostgreSQL (23505): carrera entre dos altas iguales.</summary>
    public static bool IsUniqueViolation(this DbUpdateException exception) =>
        exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}
