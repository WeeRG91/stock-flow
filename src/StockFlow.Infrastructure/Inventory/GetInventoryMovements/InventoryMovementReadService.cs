using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Inventory.GetInventoryMovements
{
    public sealed class InventoryMovementReadService : IInventoryMovementReadService
    {
        private readonly StockFlowDbContext _context;

        public InventoryMovementReadService(StockFlowDbContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
        }

        public async Task<GetInventoryMovementsResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            Guid? productId,
            Guid? warehouseId,
            StockMovementType? type,
            DateTimeOffset? from,
            DateTimeOffset? to,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var movements = _context.StockMovements.AsNoTracking();

            if (productId.HasValue || warehouseId.HasValue)
            {
                var inventories = _context.Inventories.AsNoTracking();

                if (productId is { } selectedProductId)
                {
                    inventories = inventories.Where(
                        inventory => inventory.ProductId == selectedProductId);
                }

                if (warehouseId is { } selectedWarehouseId)
                {
                    inventories = inventories.Where(
                        inventory => inventory.WarehouseId == selectedWarehouseId);
                }

                movements = movements.Where(movement =>
                    inventories.Any(inventory =>
                        inventory.Id == movement.InventoryId));
            }

            if (type is { } selectedType)
            {
                movements = movements.Where(
                    movement => movement.Type == selectedType);
            }

            if (from is { } start)
            {
                movements = movements.Where(
                    movement => movement.OccurredAt >= start);
            }

            if (to is { } end)
            {
                movements = movements.Where(
                    movement => movement.OccurredAt < end);
            }

            var offset = checked(
                (int)(((long)pageNumber - 1) * pageSize));

            var totalCount = await movements.CountAsync(cancellationToken);

            var page = movements
                .OrderByDescending(movement => movement.OccurredAt)
                .ThenByDescending(movement => movement.Id)
                .Skip(offset)
                .Take(pageSize);

            var items = await CreateQuery(page)
                .ToListAsync(cancellationToken);

            return new GetInventoryMovementsResult(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }

        private IQueryable<InventoryMovementDto> CreateQuery(
            IQueryable<StockMovement> movements)
        {
            return
                from movement in movements
                join inventory in _context.Inventories
                    on movement.InventoryId equals inventory.Id
                join product in _context.Products
                    on inventory.ProductId equals product.Id
                join warehouse in _context.Warehouses
                    on inventory.WarehouseId equals warehouse.Id
                orderby movement.OccurredAt descending, movement.Id descending
                select new InventoryMovementDto(
                    movement.Id,
                    inventory.Id,
                    product.Id,
                    product.Name,
                    product.Sku,
                    warehouse.Id,
                    warehouse.Name,
                    warehouse.Code,
                    movement.QuantityChange,
                    movement.Type,
                    movement.Reason,
                    movement.OccurredAt,
                    movement.StockCountId,
                    movement.StockCountLineId,
                    movement.ActorUserId ??
                        _context.StockCounts
                            .Where(count =>
                                count.Id == movement.StockCountId &&
                                count.AppliedAt != null)
                            .Select(count => count.AppliedByUserId)
                            .FirstOrDefault(),
                    movement.GoodsReceiptId,
                    _context.GoodsReceipts
                        .Where(receipt => receipt.Id == movement.GoodsReceiptId)
                        .Select(receipt => (Guid?)receipt.PurchaseOrderId)
                        .FirstOrDefault(),
                    movement.TransferId ??
                        _context.TransferReceipts
                            .Where(receipt => receipt.Id == movement.TransferReceiptId)
                            .Select(receipt => (Guid?)receipt.TransferId)
                            .FirstOrDefault(),
                    movement.TransferReceiptId,
                    movement.StockReservationId);
        }
    }
}
