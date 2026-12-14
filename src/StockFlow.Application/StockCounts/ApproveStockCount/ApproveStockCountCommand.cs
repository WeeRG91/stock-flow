namespace StockFlow.Application.StockCounts.ApproveStockCount
{
    public sealed record ApproveStockCountCommand(
        Guid StockCountId,
        Guid ExpectedVersion,
        string Reason);
}
