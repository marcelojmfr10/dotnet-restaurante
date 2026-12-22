using System.Globalization;

namespace RestaurantPOS.Web;

/// <summary>Formato de importes. El backend no define moneda: el símbolo viene de la configuración.</summary>
public sealed class Money(string symbol)
{
    public string Symbol => symbol;

    public string Format(decimal value) => symbol + value.ToString("N2", CultureInfo.InvariantCulture);
}
