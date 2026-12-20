using System.ComponentModel.DataAnnotations;

namespace RestaurantPOS.Infrastructure.Orders;

public sealed class TaxOptions
{
    public const string SectionName = "Tax";

    /// <summary>Tasa de IVA (0.12 = 12%). Los precios del menú ya lo incluyen.</summary>
    [Range(0.0, 1.0)]
    public decimal Rate { get; set; } = 0.12m;
}
