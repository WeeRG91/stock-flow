namespace StockFlow.Application.StockCounts.RemoveStockCountLine
{
    public sealed record RemoveStockCountLineCommand(
        Guid StockCountId,
        Guid ExpectedVersion,
        Guid StockCountLineId);
}
