using MudBlazor;

namespace RestaurantPOS.Web.Layout;

/// <summary>
/// Paleta con el naranja como protagonista (acción principal y lo activo); el resto es neutro.
/// Las pantallas usan estos colores por su nombre, sin valores sueltos.
/// </summary>
public static class AppTheme
{
    private const string Charcoal = "#1C1917";

    public static readonly MudTheme Theme = new()
    {
        PaletteLight = new PaletteLight
        {
            // Texto oscuro sobre naranja: el blanco no tiene contraste suficiente.
            Primary = "#F97316",
            PrimaryContrastText = Charcoal,
            Secondary = "#C2410C", // naranja legible como texto sobre fondo claro
            Tertiary = "#FFEDD5",
            TertiaryContrastText = Charcoal,
            Success = "#15803D",   // mesa libre
            Warning = "#F97316",   // mesa ocupada
            WarningContrastText = Charcoal,
            Info = "#1D4ED8",      // mesa reservada
            Dark = "#57534E",      // fuera de servicio
            Error = "#B91C1C",
            Background = "#FFFBF7",
            Surface = "#FFFFFF",
            AppbarBackground = Charcoal,
            AppbarText = "#FFFFFF",
            TextPrimary = Charcoal,
            TextSecondary = "#57534E"
        },
        LayoutProperties = new LayoutProperties { DefaultBorderRadius = "10px" }
    };
}
