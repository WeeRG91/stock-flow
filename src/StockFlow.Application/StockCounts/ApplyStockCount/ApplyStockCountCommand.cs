namespace StockFlow.Application.StockCounts.ApplyStockCount
{
    public sealed record ApplyStockCountCommand(
        Guid StockCountId,
        Guid ExpectedVersion);
}
