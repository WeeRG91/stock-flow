using StockFlow.Domain.Enums;

namespace StockFlow.Application.Inventory.GetInventoryMovements
{
    public interface IInventoryMovementReadService
    {
        Task<GetInventoryMovementsResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            Guid? productId,
            Guid? warehouseId,
            StockMovementType? type,
            DateTimeOffset? from,
            DateTimeOffset? to,
            CancellationToken cancellationToken = default);
    }
}
