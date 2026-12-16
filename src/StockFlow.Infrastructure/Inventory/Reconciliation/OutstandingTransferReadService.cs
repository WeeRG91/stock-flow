using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Inventory.Reconciliation
{
    public sealed class OutstandingTransferReadService : IOutstandingTransferReadService
    {
        private readonly StockFlowDbContext _context;

        public OutstandingTransferReadService(StockFlowDbContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
        }

        public async Task<GetOutstandingTransfersResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            Guid? productId,
            Guid? warehouseId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var transfers = _context.Transfers
                .AsNoTracking()
                .Where(transfer =>
                    transfer.Status == TransferStatus.Dispatched ||
                    transfer.Status == TransferStatus.PartiallyReceived);

            var outstanding =
                from transfer in transfers
                from line in transfer.Lines
                where line.DispatchedQuantity > line.ReceivedQuantity
                select new
                {
                    TransferId = transfer.Id,
                    TransferLineId = line.Id,
                    line.ProductId,
                    line.ProductSku,
                    line.ProductName,
                    transfer.SourceWarehouseId,
                    transfer.SourceWarehouseCode,
                    transfer.SourceWarehouseName,
                    transfer.DestinationWarehouseId,
                    transfer.DestinationWarehouseCode,
                    transfer.DestinationWarehouseName,
                    line.DispatchedQuantity,
                    line.ReceivedQuantity,
                    transfer.DispatchedAt,
                    transfer.DispatchedByUserId
                };

            if (productId is { } selectedProductId)
            {
                outstanding = outstanding.Where(
                    line => line.ProductId == selectedProductId);
            }

            if (warehouseId is { } selectedWarehouseId)
            {
                outstanding = outstanding.Where(line =>
                    line.SourceWarehouseId == selectedWarehouseId ||
                    line.DestinationWarehouseId == selectedWarehouseId);
            }

            var offset = checked(
                (int)(((long)pageNumber - 1) * pageSize));

            var totalCount = await outstanding.CountAsync(
                cancellationToken);

            var items = await outstanding
                .OrderByDescending(line => line.DispatchedAt)
                .ThenBy(line => line.TransferId)
                .ThenBy(line => line.TransferLineId)
                .Skip(offset)
                .Take(pageSize)
                .Select(line => new OutstandingTransferLineDto(
                    line.TransferId,
                    line.TransferLineId,
                    line.ProductId,
                    line.ProductSku,
                    line.ProductName,
                    line.SourceWarehouseId,
                    line.SourceWarehouseCode,
                    line.SourceWarehouseName,
                    line.DestinationWarehouseId,
                    line.DestinationWarehouseCode,
                    line.DestinationWarehouseName,
                    line.DispatchedQuantity,
                    line.ReceivedQuantity,
                    line.DispatchedAt,
                    line.DispatchedByUserId))
                .ToListAsync(cancellationToken);

            return new GetOutstandingTransfersResult(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
