using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantPOS.Application.Auth;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Application.Common.Security;

namespace RestaurantPOS.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(IAuthService auth, ICurrentUser currentUser) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        await auth.LoginAsync(request, cancellationToken);

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken cancellationToken)
    {
        var id = currentUser.Id ?? throw new UnauthorizedException();
        return await auth.GetUserAsync(id, cancellationToken);
    }
}
