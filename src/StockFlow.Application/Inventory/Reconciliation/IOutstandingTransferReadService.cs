using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;

namespace StockFlow.Application.Inventory.Reconciliation
{
    public interface IOutstandingTransferReadService
    {
        Task<GetOutstandingTransfersResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            Guid? productId,
            Guid? warehouseId,
            CancellationToken cancellationToken = default);
    }
}
