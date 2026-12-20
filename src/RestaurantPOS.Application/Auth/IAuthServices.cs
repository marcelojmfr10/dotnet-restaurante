using RestaurantPOS.Application.Auth.Dtos;

namespace RestaurantPOS.Application.Auth;

public interface IAuthService
{
    /// <exception cref="Common.Exceptions.UnauthorizedException">Credenciales inválidas, usuario inactivo o bloqueado.</exception>
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<UserDto> GetUserAsync(Guid userId, CancellationToken cancellationToken);
}

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken);

    Task<UserDto> GetAsync(Guid id, CancellationToken cancellationToken);

    /// <exception cref="Common.Exceptions.ConflictException">El email ya existe.</exception>
    Task<UserDto> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<UserDto> SetActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken);
}
