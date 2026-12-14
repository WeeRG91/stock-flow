namespace StockFlow.Application.StockCounts.AddStockCountLine
{
    public sealed record AddStockCountLineResult(
        Guid StockCountId,
        Guid StockCountLineId,
        Guid InventoryId,
        int CapturedQuantityOnHand,
        int CountedQuantity,
        int Variance,
        string CapturedInventoryVersion,
        DateTimeOffset CountedAt,
        Guid CountedByUserId);
}
