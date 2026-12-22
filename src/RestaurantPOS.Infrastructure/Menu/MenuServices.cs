using Microsoft.EntityFrameworkCore;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Common.Realtime;
using RestaurantPOS.Application.Menu;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Domain.Entities;
using RestaurantPOS.Infrastructure.Persistence;

namespace RestaurantPOS.Infrastructure.Menu;

internal sealed class MenuCategoryService(AppDbContext db, IRealtimeNotifier notifier) : IMenuCategoryService
{
    public async Task<IReadOnlyList<MenuCategoryDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken) =>
        await db.MenuCategories.AsNoTracking()
            .Where(c => includeInactive || c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new MenuCategoryDto(c.Id, c.Name, c.SortOrder, c.IsActive, c.Items.Count))
            .ToListAsync(cancellationToken);

    public async Task<MenuCategoryDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.MenuCategories.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new MenuCategoryDto(c.Id, c.Name, c.SortOrder, c.IsActive, c.Items.Count))
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Error.CategoryNotFound");

    public async Task<MenuCategoryDto> CreateAsync(MenuCategoryRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name!.Trim();
        await EnsureNameFreeAsync(name, exceptId: null, cancellationToken);

        var category = new MenuCategory { Name = name, SortOrder = request.SortOrder, IsActive = request.IsActive };
        db.MenuCategories.Add(category);
        await SaveAsync(cancellationToken);
        await notifier.MenuChangedAsync();
        return await GetAsync(category.Id, cancellationToken);
    }

    public async Task<MenuCategoryDto> UpdateAsync(Guid id, MenuCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await db.MenuCategories.FindAsync([id], cancellationToken)
            ?? throw new NotFoundException("Error.CategoryNotFound");
        var name = request.Name!.Trim();
        await EnsureNameFreeAsync(name, id, cancellationToken);

        category.Name = name;
        category.SortOrder = request.SortOrder;
        category.IsActive = request.IsActive;
        await SaveAsync(cancellationToken);
        await notifier.MenuChangedAsync();
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var category = await db.MenuCategories.FindAsync([id], cancellationToken)
            ?? throw new NotFoundException("Error.CategoryNotFound");
        if (await db.MenuItems.AnyAsync(i => i.MenuCategoryId == id, cancellationToken))
        {
            throw new ConflictException("Error.CategoryHasItems");
        }

        db.MenuCategories.Remove(category);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.MenuChangedAsync();
    }

    private async Task EnsureNameFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.MenuCategories.AnyAsync(c => c.Name == name && c.Id != exceptId, cancellationToken))
        {
            throw new ConflictException("Error.CategoryNameTaken");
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
            throw new ConflictException("Error.CategoryNameTaken");
        }
    }
}

internal sealed class MenuItemService(AppDbContext db, IRealtimeNotifier notifier) : IMenuItemService
{
    private static readonly System.Linq.Expressions.Expression<Func<MenuItem, MenuItemDto>> Projection =
        i => new MenuItemDto(
            i.Id, i.Name, i.Description, i.Price, i.IsAvailable, i.MenuCategoryId, i.MenuCategory!.Name);

    public async Task<IReadOnlyList<MenuItemDto>> ListAsync(
        Guid? categoryId, bool? available, string? search, CancellationToken cancellationToken)
    {
        var query = db.MenuItems.AsNoTracking();
        if (categoryId is not null)
        {
            query = query.Where(i => i.MenuCategoryId == categoryId);
        }

        if (available is not null)
        {
            query = query.Where(i => i.IsAvailable == available);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{EscapeLike(search.Trim())}%";
            query = query.Where(i => EF.Functions.ILike(i.Name, pattern, "\\"));
        }

        return await query
            .OrderBy(i => i.MenuCategory!.SortOrder).ThenBy(i => i.MenuCategory!.Name).ThenBy(i => i.Name)
            .Select(Projection)
            .ToListAsync(cancellationToken);
    }

    public async Task<MenuItemDto> GetAsync(Guid id, CancellationToken cancellationToken) =>
        await db.MenuItems.AsNoTracking().Where(i => i.Id == id).Select(Projection).FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Error.MenuItemNotFound");

    public async Task<MenuItemDto> CreateAsync(MenuItemRequest request, CancellationToken cancellationToken)
    {
        await EnsureCategoryExistsAsync(request.MenuCategoryId, cancellationToken);
        var name = request.Name!.Trim();
        await EnsureNameFreeAsync(request.MenuCategoryId, name, exceptId: null, cancellationToken);

        var item = new MenuItem
        {
            Name = name,
            Description = NormalizeDescription(request.Description),
            Price = request.Price,
            IsAvailable = request.IsAvailable,
            MenuCategoryId = request.MenuCategoryId
        };
        db.MenuItems.Add(item);
        await SaveAsync(cancellationToken);
        await notifier.MenuChangedAsync();
        return await GetAsync(item.Id, cancellationToken);
    }

    public async Task<MenuItemDto> UpdateAsync(Guid id, MenuItemRequest request, CancellationToken cancellationToken)
    {
        var item = await FindAsync(id, cancellationToken);
        await EnsureCategoryExistsAsync(request.MenuCategoryId, cancellationToken);
        var name = request.Name!.Trim();
        await EnsureNameFreeAsync(request.MenuCategoryId, name, id, cancellationToken);

        item.Name = name;
        item.Description = NormalizeDescription(request.Description);
        item.Price = request.Price;
        item.IsAvailable = request.IsAvailable;
        item.MenuCategoryId = request.MenuCategoryId;
        await SaveAsync(cancellationToken);
        await notifier.MenuChangedAsync();
        return await GetAsync(id, cancellationToken);
    }

    public async Task<MenuItemDto> SetAvailabilityAsync(Guid id, bool isAvailable, CancellationToken cancellationToken)
    {
        var item = await FindAsync(id, cancellationToken);
        item.IsAvailable = isAvailable;
        await db.SaveChangesAsync(cancellationToken);
        await notifier.MenuChangedAsync();
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await FindAsync(id, cancellationToken);
        if (await db.OrderItems.AnyAsync(o => o.MenuItemId == id, cancellationToken))
        {
            throw new ConflictException("Error.MenuItemHasOrders");
        }

        db.MenuItems.Remove(item);
        await db.SaveChangesAsync(cancellationToken);
        await notifier.MenuChangedAsync();
    }

    private static string? NormalizeDescription(string? description) =>
        string.IsNullOrWhiteSpace(description) ? null : description.Trim();

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

    private async Task<MenuItem> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await db.MenuItems.FindAsync([id], cancellationToken) ?? throw new NotFoundException("Error.MenuItemNotFound");

    private async Task EnsureCategoryExistsAsync(Guid categoryId, CancellationToken cancellationToken)
    {
        if (!await db.MenuCategories.AnyAsync(c => c.Id == categoryId, cancellationToken))
        {
            throw new NotFoundException("Error.CategoryNotFound");
        }
    }

    private async Task EnsureNameFreeAsync(Guid categoryId, string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await db.MenuItems.AnyAsync(
                i => i.MenuCategoryId == categoryId && i.Name == name && i.Id != exceptId, cancellationToken))
        {
            throw new ConflictException("Error.MenuItemNameTaken");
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
            throw new ConflictException("Error.MenuItemNameTaken");
        }
    }
}

internal sealed class MenuService(AppDbContext db) : IMenuService
{
    public async Task<IReadOnlyList<MenuCategoryWithItemsDto>> GetMenuAsync(CancellationToken cancellationToken)
    {
        var categories = await db.MenuCategories.AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.SortOrder,
                Items = c.Items.OrderBy(i => i.Name)
                    .Select(i => new MenuItemSummaryDto(i.Id, i.Name, i.Description, i.Price, i.IsAvailable))
                    .ToList()
            })
            .ToListAsync(cancellationToken);

        return [.. categories.Select(c => new MenuCategoryWithItemsDto(c.Id, c.Name, c.SortOrder, c.Items))];
    }
}
