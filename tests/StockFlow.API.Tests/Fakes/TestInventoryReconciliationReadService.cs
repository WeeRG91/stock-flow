using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation;

namespace StockFlow.API.Tests.Fakes;

public sealed class TestInventoryReconciliationReadService : IInventoryReconciliationReadService
{
    public IReadOnlyList<InventoryReconciliationDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Calls { get; private set; }
    public GetInventoryReconciliationQuery? Query { get; private set; }
    public Exception? Failure { get; set; }

    public Task<GetInventoryReconciliationResult> GetPageAsync(int pageNumber, int pageSize,
        Guid? productId, Guid? warehouseId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls++;
        Query = new(pageNumber, pageSize, productId, warehouseId);
        return Failure is null
            ? Task.FromResult(new GetInventoryReconciliationResult(Items, pageNumber, pageSize, TotalCount))
            : Task.FromException<GetInventoryReconciliationResult>(Failure);
    }
}
