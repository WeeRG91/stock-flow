namespace StockFlow.Application.Inventory.GetInventoryMovements
{
    public sealed record GetInventoryMovementsResult(
        IReadOnlyList<InventoryMovementDto> Items,
        int PageNumber,
        int PageSize,
        int TotalCount);
}
