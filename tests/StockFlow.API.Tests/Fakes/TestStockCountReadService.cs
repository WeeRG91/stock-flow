using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests.Fakes;

public sealed class TestStockCountReadService : IStockCountReadService
{
    public IReadOnlyList<StockCountSummaryDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public GetStockCountsQuery? ReceivedQuery { get; private set; }
    public int PageCallCount { get; private set; }
    public int DetailsCallCount { get; private set; }
    public Guid? ReceivedId { get; private set; }
    public StockCountDetailsDto? Details { get; set; }
    public Exception? ReadException { get; set; }

    public Task<GetStockCountsResult> GetPageAsync(int pageNumber, int pageSize,
        StockCountStatus? status, string? search, Guid? warehouseId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PageCallCount++;
        ReceivedQuery = new(pageNumber, pageSize, status, search, warehouseId);
        return ReadException is null
            ? Task.FromResult(new GetStockCountsResult(Items, pageNumber, pageSize, TotalCount))
            : Task.FromException<GetStockCountsResult>(ReadException);
    }

    public Task<StockCountDetailsDto?> GetByIdAsync(Guid stockCountId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DetailsCallCount++;
        ReceivedId = stockCountId;
        return ReadException is null
            ? Task.FromResult(Details?.Id == stockCountId ? Details : null)
            : Task.FromException<StockCountDetailsDto?>(ReadException);
    }
}
