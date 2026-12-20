using RestaurantPOS.Domain.Common;

namespace RestaurantPOS.Domain.Entities;

public class DiningArea : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public ICollection<Table> Tables { get; set; } = [];
}
