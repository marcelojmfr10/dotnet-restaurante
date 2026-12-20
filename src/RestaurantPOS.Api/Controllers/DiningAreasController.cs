using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Tables;
using RestaurantPOS.Application.Tables.Dtos;

namespace RestaurantPOS.Api.Controllers;

[ApiController]
[Route("api/dining-areas")]
public class DiningAreasController(IDiningAreaService areas) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DiningAreaDto>>> List(CancellationToken cancellationToken) =>
        Ok(await areas.ListAsync(cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DiningAreaDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await areas.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DiningAreaDto>> Create(DiningAreaRequest request, CancellationToken cancellationToken)
    {
        var area = await areas.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = area.Id }, area);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<DiningAreaDto>> Update(
        Guid id, DiningAreaRequest request, CancellationToken cancellationToken) =>
        await areas.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await areas.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
