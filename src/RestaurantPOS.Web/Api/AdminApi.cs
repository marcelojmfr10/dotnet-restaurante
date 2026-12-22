using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Menu.Dtos;
using RestaurantPOS.Application.Tables.Dtos;

namespace RestaurantPOS.Web.Api;

/// <summary>Altas, cambios y bajas reservadas al administrador. Id nulo = crear.</summary>
public sealed class AdminApi(ApiClient api)
{
    public Task<IReadOnlyList<MenuCategoryDto>> CategoriesAsync() =>
        api.GetAsync<IReadOnlyList<MenuCategoryDto>>("api/menu-categories?includeInactive=true");

    public Task<MenuCategoryDto> SaveCategoryAsync(Guid? id, MenuCategoryRequest request) =>
        SaveAsync<MenuCategoryDto>("api/menu-categories", id, request);

    public Task DeleteCategoryAsync(Guid id) => api.DeleteAsync($"api/menu-categories/{id}");

    public Task<MenuItemDto> SaveDishAsync(Guid? id, MenuItemRequest request) =>
        SaveAsync<MenuItemDto>("api/menu-items", id, request);

    public Task DeleteDishAsync(Guid id) => api.DeleteAsync($"api/menu-items/{id}");

    public Task<DiningAreaDto> SaveAreaAsync(Guid? id, DiningAreaRequest request) =>
        SaveAsync<DiningAreaDto>("api/dining-areas", id, request);

    public Task DeleteAreaAsync(Guid id) => api.DeleteAsync($"api/dining-areas/{id}");

    public Task<TableDto> SaveTableAsync(Guid? id, TableRequest request) =>
        SaveAsync<TableDto>("api/tables", id, request);

    public Task DeleteTableAsync(Guid id) => api.DeleteAsync($"api/tables/{id}");

    public Task<IReadOnlyList<UserDto>> UsersAsync() => api.GetAsync<IReadOnlyList<UserDto>>("api/users");

    public Task<UserDto> CreateUserAsync(CreateUserRequest request) => api.PostAsync<UserDto>("api/users", request);

    public Task<UserDto> SetUserActiveAsync(Guid id, bool isActive) =>
        api.PatchAsync<UserDto>($"api/users/{id}/active", new SetUserActiveRequest(isActive));

    private Task<T> SaveAsync<T>(string url, Guid? id, object request) =>
        id is null ? api.PostAsync<T>(url, request) : api.PutAsync<T>($"{url}/{id}", request);
}
