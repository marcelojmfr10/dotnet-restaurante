using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Tables;

public interface IDiningAreaService
{
    Task<IReadOnlyList<DiningAreaDto>> ListAsync(CancellationToken cancellationToken);

    Task<DiningAreaDto> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">Nombre repetido.</exception>
    Task<DiningAreaDto> CreateAsync(DiningAreaRequest request, CancellationToken cancellationToken);

    Task<DiningAreaDto> UpdateAsync(Guid id, DiningAreaRequest request, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">El área todavía tiene mesas.</exception>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface ITableService
{
    Task<IReadOnlyList<TableDto>> ListAsync(Guid? areaId, TableStatus? status, CancellationToken cancellationToken);

    Task<TableDto> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">Número de mesa repetido.</exception>
    Task<TableDto> CreateAsync(TableRequest request, CancellationToken cancellationToken);

    Task<TableDto> UpdateAsync(Guid id, TableRequest request, CancellationToken cancellationToken);

    /// <exception cref="Domain.Common.DomainException">Transición de estado no permitida.</exception>
    Task<TableDto> SetStatusAsync(Guid id, TableStatus status, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">La mesa tiene pedidos.</exception>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}
