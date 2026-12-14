namespace StockFlow.Application.StockCounts.GetStockCountInventorySnapshot
{
    public sealed record GetStockCountInventorySnapshotQuery(
        Guid StockCountId,
        Guid InventoryId);
}
