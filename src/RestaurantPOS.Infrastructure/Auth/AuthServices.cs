using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RestaurantPOS.Application.Auth;
using RestaurantPOS.Application.Auth.Dtos;
using RestaurantPOS.Application.Common.Exceptions;
using RestaurantPOS.Infrastructure.Identity;

namespace RestaurantPOS.Infrastructure.Auth;

internal sealed class AuthService(UserManager<ApplicationUser> users, IJwtTokenGenerator tokens) : IAuthService
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var user = await users.FindByEmailAsync(request.Email!);

        // Mismo error para usuario inexistente, inactivo, bloqueado o clave incorrecta (no revela cuál).
        if (user is null || !user.IsActive || await users.IsLockedOutAsync(user))
        {
            throw new UnauthorizedException("Error.InvalidCredentials");
        }

        if (!await users.CheckPasswordAsync(user, request.Password!))
        {
            await users.AccessFailedAsync(user);
            throw new UnauthorizedException("Error.InvalidCredentials");
        }

        await users.ResetAccessFailedCountAsync(user);

        var roles = await users.GetRolesAsync(user);
        var (token, expiresAt) = tokens.Generate(user, roles);
        return new LoginResponse(token, expiresAt, UserMapper.ToDto(user, roles));
    }

    public async Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString())
            ?? throw new NotFoundException("Error.UserNotFound");
        return UserMapper.ToDto(user, await users.GetRolesAsync(user));
    }
}

internal sealed class UserService(UserManager<ApplicationUser> users) : IUserService
{
    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken)
    {
        var list = await users.Users.OrderBy(u => u.Email).ToListAsync(cancellationToken);
        var result = new List<UserDto>(list.Count);
        foreach (var user in list)
        {
            result.Add(UserMapper.ToDto(user, await users.GetRolesAsync(user)));
        }

        return result;
    }

    public async Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await Find(id);
        return UserMapper.ToDto(user, await users.GetRolesAsync(user));
    }

    public async Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (await users.FindByEmailAsync(request.Email!) is not null)
        {
            throw new ConflictException("Error.EmailTaken");
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName!.Trim(),
            EmailConfirmed = true
        };

        var created = await users.CreateAsync(user, request.Password!);
        if (!created.Succeeded)
        {
            throw IdentityFailure(created);
        }

        var inRole = await users.AddToRoleAsync(user, request.Role!);
        if (!inRole.Succeeded)
        {
            await users.DeleteAsync(user);
            throw IdentityFailure(inRole);
        }

        return UserMapper.ToDto(user, [request.Role!]);
    }

    public async Task<UserDto> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken)
    {
        var user = await Find(id);
        user.IsActive = isActive;
        var updated = await users.UpdateAsync(user);
        if (!updated.Succeeded)
        {
            throw IdentityFailure(updated);
        }

        return UserMapper.ToDto(user, await users.GetRolesAsync(user));
    }

    private async Task<ApplicationUser> Find(Guid id) =>
        await users.FindByIdAsync(id.ToString()) ?? throw new NotFoundException("Error.UserNotFound");

    private static FluentValidation.ValidationException IdentityFailure(IdentityResult result) =>
        new(result.Errors.Select(e => new FluentValidation.Results.ValidationFailure(e.Code, e.Description)));
}

internal static class UserMapper
{
    public static UserDto ToDto(ApplicationUser user, IEnumerable<string> roles) =>
        new(user.Id, user.Email!, user.FullName, [.. roles], user.IsActive);
}
