namespace StockFlow.Application.StockCounts.CreateStockCount
{
    public sealed record CreateStockCountCommand(
        Guid WarehouseId,
        string Reference);
}
