using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Application.Tables.Dtos;

public sealed record DiningAreaRequest(string? Name);

public sealed record DiningAreaDto(Guid Id, string Name, int TableCount);

public sealed record TableRequest(int Number, int Capacity, Guid DiningAreaId);

public sealed record SetTableStatusRequest(TableStatus Status);

public sealed record TableDto(
    Guid Id,
    int Number,
    int Capacity,
    TableStatus Status,
    Guid DiningAreaId,
    string DiningAreaName);
