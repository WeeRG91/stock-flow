namespace StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation
{
    public sealed record GetInventoryReconciliationQuery(
        int PageNumber = 1,
        int PageSize = 20,
        Guid? ProductId = null,
        Guid? WarehouseId = null);
}
