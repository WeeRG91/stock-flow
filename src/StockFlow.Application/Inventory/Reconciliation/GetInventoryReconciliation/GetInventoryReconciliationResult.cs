namespace StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation
{
    public sealed record GetInventoryReconciliationResult(
        IReadOnlyList<InventoryReconciliationDto> Items,
        int PageNumber,
        int PageSize,
        int TotalCount);
}
