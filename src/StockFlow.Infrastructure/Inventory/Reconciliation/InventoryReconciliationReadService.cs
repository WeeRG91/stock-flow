using Microsoft.EntityFrameworkCore;
using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Inventory.Reconciliation
{
    public sealed class InventoryReconciliationReadService : IInventoryReconciliationReadService
    {
        private readonly StockFlowDbContext _context;

        public InventoryReconciliationReadService(StockFlowDbContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
        }

        public async Task<GetInventoryReconciliationResult> GetPageAsync(
            int pageNumber,
            int pageSize,
            Guid? productId,
            Guid? warehouseId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var inventories = _context.Inventories
                .AsNoTracking()
                .AsSingleQuery();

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

            var offset = checked(
                (int)(((long)pageNumber - 1) * pageSize));

            var totalCount = await inventories.CountAsync(cancellationToken);

            var balances =
                from inventory in inventories
                join product in _context.Products
                    on inventory.ProductId equals product.Id
                join warehouse in _context.Warehouses
                    on inventory.WarehouseId equals warehouse.Id
                orderby product.Name, warehouse.Name, inventory.Id
                select new
                {
                    InventoryId = inventory.Id,
                    ProductId = product.Id,
                    ProductName = product.Name,
                    product.Sku,
                    WarehouseId = warehouse.Id,
                    WarehouseName = warehouse.Name,
                    WarehouseCode = warehouse.Code,
                    inventory.QuantityOnHand,
                    inventory.QuantityReserved
                };

            var items = await balances
                .Skip(offset)
                .Take(pageSize)
                .Select(balance => new InventoryReconciliationDto(
                    balance.InventoryId,
                    balance.ProductId,
                    balance.ProductName,
                    balance.Sku,
                    balance.WarehouseId,
                    balance.WarehouseName,
                    balance.WarehouseCode,
                    balance.QuantityOnHand,
                    balance.QuantityReserved,

                    _context.StockReservations
                        .Where(reservation =>
                            reservation.InventoryId == balance.InventoryId &&
                            reservation.Status == StockReservationStatus.Active)
                        .Sum(reservation => (long?)reservation.Quantity) ?? 0L,

                    _context.StockMovements
                        .LongCount(movement =>
                            movement.InventoryId == balance.InventoryId),

                    _context.StockMovements
                        .Where(movement =>
                            movement.InventoryId == balance.InventoryId)
                        .Sum(movement =>
                            (long?)movement.QuantityChange) ?? 0L))
                .ToListAsync(cancellationToken);

            return new GetInventoryReconciliationResult(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }
    }
}
