namespace StockFlow.Application.StockCounts.RejectStockCount
{
    public sealed record RejectStockCountCommand(
        Guid StockCountId,
        Guid ExpectedVersion,
        string Reason);
}
