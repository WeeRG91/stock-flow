using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts
{
    public interface IStockCountReadService
    {
        Task<GetStockCountsResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            StockCountStatus? status,
            string? search,
            Guid? warehouseId,
            CancellationToken cancellationToken = default);

        Task<StockCountDetailsDto?> GetByIdAsync(
            Guid stockCountId,
            CancellationToken cancellationToken = default);
    }
}
