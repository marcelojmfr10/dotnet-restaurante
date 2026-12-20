using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Common.Security;
using RestaurantPOS.Application.Menu;
using RestaurantPOS.Application.Menu.Dtos;

namespace RestaurantPOS.Api.Controllers;

/// <summary>Carta completa (categorías activas con sus platos) para tomar pedidos.</summary>
[ApiController]
[Route("api/menu")]
public class MenuController(IMenuService menu) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MenuCategoryWithItemsDto>>> Get(CancellationToken cancellationToken) =>
        Ok(await menu.GetMenuAsync(cancellationToken));
}

[ApiController]
[Route("api/menu-categories")]
public class MenuCategoriesController(IMenuCategoryService categories) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MenuCategoryDto>>> List(
        [FromQuery] bool includeInactive, CancellationToken cancellationToken) =>
        Ok(await categories.ListAsync(includeInactive, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MenuCategoryDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await categories.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MenuCategoryDto>> Create(
        MenuCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await categories.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = category.Id }, category);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MenuCategoryDto>> Update(
        Guid id, MenuCategoryRequest request, CancellationToken cancellationToken) =>
        await categories.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await categories.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[ApiController]
[Route("api/menu-items")]
public class MenuItemsController(IMenuItemService items) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MenuItemDto>>> List(
        [FromQuery] Guid? categoryId,
        [FromQuery] bool? available,
        [FromQuery] string? search,
        CancellationToken cancellationToken) =>
        Ok(await items.ListAsync(categoryId, available, search, cancellationToken));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MenuItemDto>> Get(Guid id, CancellationToken cancellationToken) =>
        await items.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MenuItemDto>> Create(MenuItemRequest request, CancellationToken cancellationToken)
    {
        var item = await items.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = item.Id }, item);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<MenuItemDto>> Update(
        Guid id, MenuItemRequest request, CancellationToken cancellationToken) =>
        await items.UpdateAsync(id, request, cancellationToken);

    /// <summary>Cocina marca un plato como agotado (o de nuevo disponible).</summary>
    [HttpPatch("{id:guid}/availability")]
    [Authorize(Roles = $"{Roles.Admin},{Roles.Kitchen}")]
    public async Task<ActionResult<MenuItemDto>> SetAvailability(
        Guid id, SetAvailabilityRequest request, CancellationToken cancellationToken) =>
        await items.SetAvailabilityAsync(id, request.IsAvailable, cancellationToken);

    [HttpDelete("{id:guid}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await items.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
