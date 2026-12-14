namespace StockFlow.Application.StockCounts.SubmitStockCount
{
    public sealed record SubmitStockCountCommand(
        Guid StockCountId,
        Guid ExpectedVersion);
}
