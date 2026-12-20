using RestaurantPOS.Domain.Common;

namespace RestaurantPOS.Domain.Entities;

public class MenuItem : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>Precio de venta con IVA incluido.</summary>
    public decimal Price { get; set; }

    public bool IsAvailable { get; set; } = true;
    public Guid MenuCategoryId { get; set; }
    public MenuCategory? MenuCategory { get; set; }

    /// <summary>El plato debe estar disponible y su categoría activa (si está cargada).</summary>
    public void EnsureCanBeOrdered()
    {
        if (!IsAvailable || MenuCategory is { IsActive: false })
        {
            throw new DomainException("Error.MenuItemUnavailable", Name);
        }
    }
}
