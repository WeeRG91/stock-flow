namespace StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers
{
    public sealed record GetOutstandingTransfersQuery(
        int PageNumber = 1,
        int PageSize = 20,
        Guid? ProductId = null,
        Guid? WarehouseId = null);
}
