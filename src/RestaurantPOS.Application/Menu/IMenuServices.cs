using RestaurantPOS.Application.Menu.Dtos;

namespace RestaurantPOS.Application.Menu;

public interface IMenuCategoryService
{
    Task<IReadOnlyList<MenuCategoryDto>> ListAsync(bool includeInactive, CancellationToken cancellationToken);

    Task<MenuCategoryDto> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">Nombre repetido.</exception>
    Task<MenuCategoryDto> CreateAsync(MenuCategoryRequest request, CancellationToken cancellationToken);

    Task<MenuCategoryDto> UpdateAsync(Guid id, MenuCategoryRequest request, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">La categoría todavía tiene platos.</exception>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IMenuItemService
{
    Task<IReadOnlyList<MenuItemDto>> ListAsync(
        Guid? categoryId, bool? available, string? search, CancellationToken cancellationToken);

    Task<MenuItemDto> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">Nombre repetido en la categoría.</exception>
    Task<MenuItemDto> CreateAsync(MenuItemRequest request, CancellationToken cancellationToken);

    Task<MenuItemDto> UpdateAsync(Guid id, MenuItemRequest request, CancellationToken cancellationToken);

    Task<MenuItemDto> SetAvailabilityAsync(Guid id, bool isAvailable, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">El plato aparece en pedidos.</exception>
    Task DeleteAsync(Guid id, CancellationToken cancellationToken);
}

public interface IMenuService
{
    Task<IReadOnlyList<MenuCategoryWithItemsDto>> GetMenuAsync(CancellationToken cancellationToken);
}
