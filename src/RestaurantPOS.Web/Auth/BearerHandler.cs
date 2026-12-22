using System.Globalization;
using System.Net;
using System.Net.Http.Headers;

namespace RestaurantPOS.Web.Auth;

/// <summary>Agrega token e idioma; un 401 con token cierra la sesión.</summary>
public sealed class BearerHandler(SessionStore session) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var current = await session.GetAsync();
        if (current is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current.Token);
        }

        request.Headers.AcceptLanguage.Add(
            new StringWithQualityHeaderValue(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName));

        var response = await base.SendAsync(request, cancellationToken);
        if (current is not null && response.StatusCode == HttpStatusCode.Unauthorized)
        {
            await session.ClearAsync();
        }

        return response;
    }
}
