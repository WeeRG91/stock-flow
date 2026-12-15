namespace StockFlow.Application.StockCounts
{
    public sealed record StockCountLineDto(
        Guid Id,
        Guid InventoryId,
        Guid ProductId,
        string ProductSku,
        string ProductName,
        int CapturedQuantityOnHand,
        int CountedQuantity,
        string CapturedInventoryVersion,
        DateTimeOffset CountedAt,
        Guid CountedByUserId,
        string Notes,
        Guid? StockMovementId)
    {
        public int Variance => checked(CountedQuantity - CapturedQuantityOnHand);
    }
}
