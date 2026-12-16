using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests.Fakes;

public sealed class TestInventoryMovementReadService : IInventoryMovementReadService
{
    public IReadOnlyList<InventoryMovementDto> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public int Calls { get; private set; }
    public GetInventoryMovementsQuery? Query { get; private set; }
    public Exception? Failure { get; set; }

    public Task<GetInventoryMovementsResult> GetPageAsync(int pageNumber, int pageSize,
        Guid? productId, Guid? warehouseId, StockMovementType? type,
        DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Calls++;
        Query = new(pageNumber, pageSize, productId, warehouseId, type, from, to);
        return Failure is null
            ? Task.FromResult(new GetInventoryMovementsResult(Items, pageNumber, pageSize, TotalCount))
            : Task.FromException<GetInventoryMovementsResult>(Failure);
    }
}
