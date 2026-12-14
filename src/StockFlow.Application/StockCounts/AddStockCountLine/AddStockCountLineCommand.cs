namespace StockFlow.Application.StockCounts.AddStockCountLine
{
    public sealed record AddStockCountLineCommand(
        Guid StockCountId,
        Guid ExpectedVersion,
        Guid InventoryId,
        string ExpectedInventoryVersion,
        int CountedQuantity,
        string Notes);
}
