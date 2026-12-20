using RestaurantPOS.Domain.Common;
using RestaurantPOS.Domain.Enums;

namespace RestaurantPOS.Domain.Entities;

public class Table : BaseEntity
{
    public int Number { get; set; }
    public int Capacity { get; set; }
    public TableStatus Status { get; set; } = TableStatus.Available;
    public Guid DiningAreaId { get; set; }
    public DiningArea? DiningArea { get; set; }

    /// <summary>Ocupa la mesa al abrir un pedido. Solo desde Available o Reserved.</summary>
    public void Occupy()
    {
        if (Status is not (TableStatus.Available or TableStatus.Reserved))
        {
            throw new DomainException("Error.TableNotAvailable", Number);
        }

        Status = TableStatus.Occupied;
    }

    /// <summary>Libera la mesa al cerrar o cancelar el pedido.</summary>
    public void Release()
    {
        if (Status != TableStatus.Occupied)
        {
            throw new DomainException("Error.TableNotOccupied", Number);
        }

        Status = TableStatus.Available;
    }

    /// <summary>
    /// Cambio manual (reservar, liberar, fuera de servicio). Occupied solo lo fija un pedido,
    /// y una mesa ocupada no cambia hasta cerrar su pedido.
    /// </summary>
    public void ChangeStatusManually(TableStatus target)
    {
        if (target == TableStatus.Occupied)
        {
            throw new DomainException("Error.TableCannotSetOccupied");
        }

        if (Status == TableStatus.Occupied)
        {
            throw new DomainException("Error.TableOccupied", Number);
        }

        Status = target;
    }
}
