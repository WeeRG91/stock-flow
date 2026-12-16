using StockFlow.Domain.Enums;

namespace StockFlow.Application.Inventory.GetInventoryMovements
{
    public sealed record GetInventoryMovementsQuery(
        int PageNumber = 1,
        int PageSize = 20,
        Guid? ProductId = null,
        Guid? WarehouseId = null,
        StockMovementType? Type = null,
        DateTimeOffset? From = null,
        DateTimeOffset? To = null);
}
