using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Orders.Dtos;
using RestaurantPOS.Application.Payments;
using RestaurantPOS.Application.Payments.Dtos;

namespace RestaurantPOS.Api.Controllers;

[ApiController]
[Route("api/orders/{orderId:guid}/payments")]
public class PaymentsController(IPaymentService payments) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Cashier},{Roles.Waiter}")]
    public async Task<ActionResult<IReadOnlyList<PaymentDto>>> List(Guid orderId, CancellationToken cancellationToken) =>
        Ok(await payments.ListAsync(orderId, cancellationToken));

    /// <summary>
    /// Cobra (total o parcial). Sin "amount" cobra todo el saldo. Si los pagos cubren el total,
    /// el pedido se cierra y la mesa queda libre. La propina no cuenta para el total.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Cashier}")]
    public async Task<ActionResult<OrderDto>> Register(
        Guid orderId, RegisterPaymentRequest request, CancellationToken cancellationToken)
    {
        var order = await payments.RegisterAsync(orderId, request, cancellationToken);
        return CreatedAtAction(nameof(List), new { orderId }, order);
    }
}
