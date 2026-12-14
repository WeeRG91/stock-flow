namespace StockFlow.Application.StockCounts.GetStockCountInventorySnapshot
{
    public sealed record GetStockCountInventorySnapshotResult(
        Guid StockCountId,
        Guid StockCountVersion,
        Guid InventoryId,
        Guid ProductId,
        string ProductSku,
        string ProductName,
        Guid WarehouseId,
        int QuantityOnHand,
        int QuantityReserved,
        string InventoryVersion);
}
