using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Orders;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Api.Controllers;

[ApiController]
[Route("api/orders")]
public class OrdersController(IOrderService orders) : ControllerBase
{
    private const string WaiterOrAdmin = $"{Roles.Admin},{Roles.Waiter}";

    /// <summary>Pedidos. Por defecto solo los abiertos; usar ?status= para otros. ?mine=true = solo los propios.</summary>
    [HttpGet]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Waiter},{Roles.Cashier}")]
    public async Task<ActionResult<IReadOnlyList<OrderSummaryDto>>> List(
        [FromQuery] OrderStatus? status,
        [FromQuery] Guid? tableId,
        [FromQuery] bool mine,
        CancellationToken cancellationToken) =>
        Ok(await orders.ListAsync(status ?? OrderStatus.Open, tableId, mine, cancellationToken));

    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Waiter},{Roles.Cashier}")]
    public async Task<ActionResult<OrderDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await orders.GetAsync(id, cancellationToken);

    /// <summary>Abre un pedido y ocupa la mesa.</summary>
    [HttpPost]
    [Authorize(Roles = WaiterOrAdmin)]
    public async Task<ActionResult<OrderDto>> Open(OpenOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await orders.OpenAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = order.Id }, order);
    }

    [HttpPost("{id:guid}/items")]
    [Authorize(Roles = WaiterOrAdmin)]
    public async Task<ActionResult<OrderDto>> AddItem(
        Guid id, AddOrderItemRequest request, CancellationToken cancellationToken) =>
        await orders.AddItemAsync(id, request, cancellationToken);

    /// <summary>Quita un plato (si ya se envió a cocina y no empezó, queda cancelado).</summary>
    [HttpDelete("{id:guid}/items/{itemId:guid}")]
    [Authorize(Roles = WaiterOrAdmin)]
    public async Task<ActionResult<OrderDto>> RemoveItem(Guid id, Guid itemId, CancellationToken cancellationToken) =>
        await orders.RemoveItemAsync(id, itemId, cancellationToken);

    [HttpPost("{id:guid}/send")]
    [Authorize(Roles = WaiterOrAdmin)]
    public async Task<ActionResult<OrderDto>> SendToKitchen(Guid id, CancellationToken cancellationToken) =>
        await orders.SendToKitchenAsync(id, cancellationToken);

    /// <summary>Cocina: InPreparation / Ready. Mesero: Served.</summary>
    [HttpPatch("{id:guid}/items/{itemId:guid}/status")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Waiter},{Roles.Kitchen}")]
    public async Task<ActionResult<OrderDto>> SetItemStatus(
        Guid id, Guid itemId, SetOrderItemStatusRequest request, CancellationToken cancellationToken) =>
        await orders.SetItemStatusAsync(id, itemId, request.Status, cancellationToken);

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = WaiterOrAdmin)]
    public async Task<ActionResult<OrderDto>> Cancel(Guid id, CancellationToken cancellationToken) =>
        await orders.CancelAsync(id, cancellationToken);
}

[ApiController]
[Route("api/kitchen")]
[Authorize(Roles = $"{Roles.Admin},{Roles.Kitchen}")]
public class KitchenController(IKitchenService kitchen) : ControllerBase
{
    /// <summary>Platos pendientes de preparar o recoger, del más antiguo al más nuevo.</summary>
    [HttpGet("items")]
    public async Task<ActionResult<IReadOnlyList<KitchenItemDto>>> Items(
        [FromQuery] OrderItemStatus? status, CancellationToken cancellationToken) =>
        Ok(await kitchen.ListAsync(status, cancellationToken));
}
