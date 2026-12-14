using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.CreateStockCount
{
    public sealed record CreateStockCountResult(
        Guid StockCountId,
        Guid WarehouseId,
        string Reference,
        StockCountStatus Status,
        DateTimeOffset CreatedAt,
        Guid CreatedByUserId);
}
