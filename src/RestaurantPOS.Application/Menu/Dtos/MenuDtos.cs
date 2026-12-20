namespace RestaurantPOS.Application.Menu.Dtos;

public sealed record MenuCategoryRequest(string? Name, int SortOrder, bool IsActive = true);

public sealed record MenuCategoryDto(Guid Id, string Name, int SortOrder, bool IsActive, int ItemCount);

public sealed record MenuItemRequest(
    string? Name,
    string? Description,
    decimal Price,
    Guid MenuCategoryId,
    bool IsAvailable = true);

public sealed record MenuItemDto(
    Guid Id,
    string Name,
    string? Description,
    decimal Price,
    bool IsAvailable,
    Guid MenuCategoryId,
    string MenuCategoryName);

public sealed record SetAvailabilityRequest(bool IsAvailable);

/// <summary>Carta completa para tomar pedidos: categorías activas con sus platos.</summary>
public sealed record MenuCategoryWithItemsDto(
    Guid Id,
    string Name,
    int SortOrder,
    IReadOnlyList<MenuItemSummaryDto> Items);

public sealed record MenuItemSummaryDto(Guid Id, string Name, string? Description, decimal Price, bool IsAvailable);
