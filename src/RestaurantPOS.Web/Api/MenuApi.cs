using RestaurantPOS.Application.Menu.Dtos;

namespace RestaurantPOS.Web.Api;

public sealed class MenuApi(ApiClient api)
{
    /// <summary>Carta para pedidos: categorías activas con sus platos.</summary>
    public Task<IReadOnlyList<MenuCategoryWithItemsDto>> MenuAsync() =>
        api.GetAsync<IReadOnlyList<MenuCategoryWithItemsDto>>("api/menu");
}
