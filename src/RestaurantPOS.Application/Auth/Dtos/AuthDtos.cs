namespace RestaurantPOS.Application.Auth.Dtos;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record LoginResponse(string Token, DateTime ExpiresAt, UserDto User);

public sealed record UserDto(Guid Id, string Email, string FullName, IReadOnlyList<string> Roles, bool IsActive);

public sealed record CreateUserRequest(string? Email, string? Password, string? FullName, string? Role);

public sealed record SetUserActiveRequest(bool IsActive);
