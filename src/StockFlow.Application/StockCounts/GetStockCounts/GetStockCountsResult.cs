namespace StockFlow.Application.StockCounts.GetStockCounts
{
    public sealed record GetStockCountsResult(
        IReadOnlyList<StockCountSummaryDto> Items,
        int PageNumber,
        int PageSize,
        int TotalCount);
}
