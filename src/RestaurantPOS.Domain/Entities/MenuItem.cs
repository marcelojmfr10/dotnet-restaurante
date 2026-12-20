using RestaurantPOS.Domain.Common;

namespace RestaurantPOS.Domain.Entities;

public class MenuItem : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public bool IsAvailable { get; set; } = true;
    public Guid MenuCategoryId { get; set; }
    public MenuCategory? MenuCategory { get; set; }
}
