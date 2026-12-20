using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Tables;
using RestaurantPOS.Application.Tables.Dtos;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Api.Controllers;

[ApiController]
[Route("api/tables")]
public class TablesController(ITableService tables) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TableDto>>> List(
        [FromQuery] Guid? areaId, [FromQuery] TableStatus? status, CancellationToken cancellationToken) =>
        Ok(await tables.ListAsync(areaId, status, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TableDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await tables.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<TableDto>> Create(TableRequest request, CancellationToken cancellationToken)
    {
        var table = await tables.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = table.Id }, table);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<TableDto>> Update(
        Guid id, TableRequest request, CancellationToken cancellationToken) =>
        await tables.UpdateAsync(id, request, cancellationToken);

    /// <summary>Reservar, liberar o poner fuera de servicio. "Occupied" solo lo fija un pedido.</summary>
    [HttpPatch("{id:guid}/status")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Waiter},{Roles.Cashier}")]
    public async Task<ActionResult<TableDto>> SetStatus(
        Guid id, SetTableStatusRequest request, CancellationToken cancellationToken) =>
        await tables.SetStatusAsync(id, request.Status, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await tables.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
