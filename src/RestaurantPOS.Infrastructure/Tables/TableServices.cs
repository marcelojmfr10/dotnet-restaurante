using Microsoft.EntityFrameworkCore;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Common.Realtime;
using RestaurantPOS.Application.Tables;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Domain.Enums;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Infrastructure.Tables;

internal sealed class DiningAreaService(AppDbContext db, IRealtimeNotifier notifier) : IDiningAreaService
{
    public async Task<IReadOnlyList<DiningAreaDto>> ListAsync(CancellationToken cancellationToken) =>
        await db.DiningAreas.AsNoTracking()
            .OrderBy(a => a.Name)
            .Select(a => new DiningAreaDto(a.Id, a.Name, a.Tables.Count))
            .ToListAsync(cancellationToken);

    public async Task<DiningAreaDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.DiningAreas.AsNoTracking()
            .Where(a => a.Id == id)
            .Select(a => new DiningAreaDto(a.Id, a.Name, a.Tables.Count))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Error.AreaNotFound");

    public async Task<DiningAreaDto> CreateAsync(DiningAreaRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name!.Trim();
        await EnsureNameFreeAsync(name, exceptId: null, cancellationToken);

        var area = new DiningArea { Name = name };
        db.DiningAreas.Add(area);
        await SaveAsync(cancellationToken);
        await notifier.TablesChangedAsync();
        return new DiningAreaDto(area.Id, area.Name, 0);
    }

    public async Task<DiningAreaDto> UpdateAsync(Guid id, DiningAreaRequest request, CancellationToken cancellationToken)
    {
        var area = await db.DiningAreas.FindAsync([id], cancellationToken)
            ?? throw new NotFoundException("Error.AreaNotFound");
        var name = request.Name!.Trim();
        await EnsureNameFreeAsync(name, id, cancellationToken);

        area.Name = name;
        await SaveAsync(cancellationToken);
        await notifier.TablesChangedAsync();
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var area = await db.DiningAreas.FindAsync([id], cancellationToken)
            ?? throw new NotFoundException("Error.AreaNotFound");
        if (await db.Tables.AnyAsync(t => t.DiningAreaId == id, cancellationToken))
        {
            throw new ConflictException("Error.AreaHasTables");
        }

        db.DiningAreas.Remove(area);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.TablesChangedAsync();
    }

    private async Task EnsureNameFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.DiningAreas.AnyAsync(a => a.Name == name && a.Id != exceptId, cancellationToken))
        {
            throw new ConflictException("Error.AreaNameTaken");
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ConflictException("Error.AreaNameTaken");
        }
    }
}

internal sealed class TableService(AppDbContext db, IRealtimeNotifier notifier) : ITableService
{
    public async Task<IReadOnlyList<TableDto>> ListAsync(
        Guid? areaId, TableStatus? status, CancellationToken cancellationToken)
    {
        var query = db.Tables.AsNoTracking();
        if (areaId is not null)
        {
            query = query.Where(t => t.DiningAreaId == areaId);
        }

        if (status is not null)
        {
            query = query.Where(t => t.Status == status);
        }

        return await query.OrderBy(t => t.Number).Select(Projection).ToListAsync(cancellationToken);
    }

    public async Task<TableDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Tables.AsNoTracking().Where(t => t.Id == id).Select(Projection).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Error.TableNotFound");

    public async Task<TableDto> CreateAsync(TableRequest request, CancellationToken cancellationToken)
    {
        await EnsureAreaExistsAsync(request.DiningAreaId, cancellationToken);
        await EnsureNumberFreeAsync(request.Number, exceptId: null, cancellationToken);

        var table = new Table
        {
            Number = request.Number,
            Capacity = request.Capacity,
            DiningAreaId = request.DiningAreaId
        };
        db.Tables.Add(table);
        await SaveAsync(cancellationToken);
        await notifier.TablesChangedAsync();
        return await GetAsync(table.Id, cancellationToken);
    }

    public async Task<TableDto> UpdateAsync(Guid id, TableRequest request, CancellationToken cancellationToken)
    {
        var table = await FindAsync(id, cancellationToken);
        await EnsureAreaExistsAsync(request.DiningAreaId, cancellationToken);
        await EnsureNumberFreeAsync(request.Number, id, cancellationToken);

        table.Number = request.Number;
        table.Capacity = request.Capacity;
        table.DiningAreaId = request.DiningAreaId;
        await SaveAsync(cancellationToken);
        await notifier.TablesChangedAsync();
        return await GetAsync(id, cancellationToken);
    }

    public async Task<TableDto> SetStatusAsync(Guid id, TableStatus status, CancellationToken cancellationToken)
    {
        var table = await FindAsync(id, cancellationToken);
        table.ChangeStatusManually(status);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.TablesChangedAsync();
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var table = await FindAsync(id, cancellationToken);
        if (await db.Orders.AnyAsync(o => o.TableId == id, cancellationToken))
        {
            throw new ConflictException("Error.TableHasOrders");
        }

        db.Tables.Remove(table);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.TablesChangedAsync();
    }

    private static readonly System.Linq.Expressions.Expression<Func<Table, TableDto>> Projection =
        t => new TableDto(t.Id, t.Number, t.Capacity, t.Status, t.DiningAreaId, t.DiningArea!.Name);

    private async Task<Table> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.Tables.FindAsync([id], cancellationToken) ?? throw new NotFoundException("Error.TableNotFound");

    private async Task EnsureAreaExistsAsync(Guid areaId, CancellationToken cancellationToken)
    {
        if (!await db.DiningAreas.AnyAsync(a => a.Id == areaId, cancellationToken))
        {
            throw new NotFoundException("Error.AreaNotFound");
        }
    }

    private async Task EnsureNumberFreeAsync(int number, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.Tables.AnyAsync(t => t.Number == number && t.Id != exceptId, cancellationToken))
        {
            throw new ConflictException("Error.TableNumberTaken");
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.IsUniqueViolation())
        {
            throw new ConflictException("Error.TableNumberTaken");
        }
    }
}
