using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.ApplyStockCount
{
    public sealed record ApplyStockCountResult(
        Guid StockCountId,
        StockCountStatus Status,
        DateTimeOffset AppliedAt,
        Guid AppliedByUserId,
        IReadOnlyList<AppliedStockCountLineResult> Lines);

    public sealed record AppliedStockCountLineResult(
        Guid StockCountLineId,
        Guid InventoryId,
        int QuantityChange,
        int QuantityOnHand,
        int QuantityReserved,
        int QuantityAvailable,
        Guid? StockMovementId);
}
