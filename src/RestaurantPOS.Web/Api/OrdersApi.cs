using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Web.Api;

public sealed class OrdersApi(ApiClient api)
{
    public Task<IReadOnlyList<OrderSummaryDto>> OpenOrdersAsync() =>
        api.GetAsync<IReadOnlyList<OrderSummaryDto>>("api/orders");

    public Task<IReadOnlyList<KitchenItemDto>> KitchenAsync() =>
        api.GetAsync<IReadOnlyList<KitchenItemDto>>("api/kitchen/items");

    public Task<OrderDto> GetAsync(Guid id) => api.GetAsync<OrderDto>($"api/orders/{id}");

    public Task<OrderDto> OpenAsync(Guid tableId) => api.PostAsync<OrderDto>("api/orders", new OpenOrderRequest(tableId));

    public Task<OrderDto> AddItemAsync(Guid orderId, AddOrderItemRequest request) =>
        api.PostAsync<OrderDto>($"api/orders/{orderId}/items", request);

    public Task<OrderDto> RemoveItemAsync(Guid orderId, Guid itemId) =>
        api.DeleteAsync<OrderDto>($"api/orders/{orderId}/items/{itemId}");

    public Task<OrderDto> SendAsync(Guid orderId) => api.PostAsync<OrderDto>($"api/orders/{orderId}/send");

    public Task<OrderDto> SetItemStatusAsync(Guid orderId, Guid itemId, OrderItemStatus status) =>
        api.PatchAsync<OrderDto>($"api/orders/{orderId}/items/{itemId}/status", new SetOrderItemStatusRequest(status));

    public Task<OrderDto> PayAsync(Guid orderId, RegisterPaymentRequest request) =>
        api.PostAsync<OrderDto>($"api/orders/{orderId}/payments", request);

    public Task<OrderDto> CancelAsync(Guid orderId) => api.PostAsync<OrderDto>($"api/orders/{orderId}/cancel");
}
