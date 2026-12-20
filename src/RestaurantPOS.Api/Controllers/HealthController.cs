using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using RestaurantPOS.Application.Resources;

namespace RestaurantPOS.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HealthController(IStringLocalizer<Messages> localizer) : ControllerBase
{
    [HttpGet]
    public IActionResult Get() => Ok(new { status = "ok", message = localizer["Health.Ok"].Value });
}
