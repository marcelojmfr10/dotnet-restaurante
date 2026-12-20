namespace RestaurantPOS.Domain.Enums;

public enum OrderItemStatus
{
    Pending = 0,
    SentToKitchen = 1,
    InPreparation = 2,
    Ready = 3,
    Served = 4,
    Cancelled = 5
}
