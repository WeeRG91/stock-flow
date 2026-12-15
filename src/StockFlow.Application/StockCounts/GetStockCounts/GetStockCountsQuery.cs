using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.GetStockCounts
{
    public sealed record GetStockCountsQuery(
        int PageNumber = 1,
        int PageSize = 20,
        StockCountStatus? Status = null,
        string? Search = null,
        Guid? WarehouseId = null);
}
