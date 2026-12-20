using System.Globalization;
using Microsoft.AspNetCore.Builder;

namespace RestaurantPOS.Api.Localization;

public static class LocalizationExtensions
{
    public const string DefaultCulture = "es";

    public static readonly string[] SupportedCultures = ["es", "en"];

    /// <summary>Cultura por request: ?culture=en o header Accept-Language. Por defecto es.</summary>
    public static IApplicationBuilder UseAppLocalization(this IApplicationBuilder app)
    {
        var cultures = SupportedCultures.Select(c => new CultureInfo(c)).ToList();
        return app.UseRequestLocalization(new RequestLocalizationOptions
        {
            DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(DefaultCulture),
            SupportedCultures = cultures,
            SupportedUICultures = cultures
        });
    }
}
