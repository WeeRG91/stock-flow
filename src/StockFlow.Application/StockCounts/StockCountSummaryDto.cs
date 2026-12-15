using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts
{
    public sealed record StockCountSummaryDto(
        Guid Id,
        Guid WarehouseId,
        string WarehouseCode,
        string WarehouseName,
        string Reference,
        StockCountStatus Status,
        DateTimeOffset CreatedAt,
        int LineCount);
}
