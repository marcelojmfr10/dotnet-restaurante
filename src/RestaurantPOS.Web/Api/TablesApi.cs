using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Web.Api;

public sealed class TablesApi(ApiClient api)
{
    public Task<IReadOnlyList<DiningAreaDto>> AreasAsync() => api.GetAsync<IReadOnlyList<DiningAreaDto>>("api/dining-areas");

    public Task<IReadOnlyList<TableDto>> ListAsync() => api.GetAsync<IReadOnlyList<TableDto>>("api/tables");

    public Task<TableDto> SetStatusAsync(Guid id, TableStatus status) =>
        api.PatchAsync<TableDto>($"api/tables/{id}/status", new SetTableStatusRequest(status));
}
