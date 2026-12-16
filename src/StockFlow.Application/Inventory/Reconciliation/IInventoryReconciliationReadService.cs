using StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation;

namespace StockFlow.Application.Inventory.Reconciliation
{
    public interface IInventoryReconciliationReadService
    {
        Task<GetInventoryReconciliationResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            Guid? productId,
            Guid? warehouseId,
            CancellationToken cancellationToken = default);
    }
}
