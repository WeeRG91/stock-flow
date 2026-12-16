using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;

namespace StockFlow.API.Tests.Fakes;

public sealed class TestOutstandingTransferReadService : IOutstandingTransferReadService
{
    public IReadOnlyList<OutstandingTransferLineDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Calls { get; private set; }
    public GetOutstandingTransfersQuery? Query { get; private set; }
    public Exception? Failure { get; set; }

    public Task<GetOutstandingTransfersResult> GetPageAsync(int pageNumber, int pageSize,
        Guid? productId, Guid? warehouseId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls++;
        Query = new(pageNumber, pageSize, productId, warehouseId);
        return Failure is null
            ? Task.FromResult(new GetOutstandingTransfersResult(Items, pageNumber, pageSize, TotalCount))
            : Task.FromException<GetOutstandingTransfersResult>(Failure);
    }
}
