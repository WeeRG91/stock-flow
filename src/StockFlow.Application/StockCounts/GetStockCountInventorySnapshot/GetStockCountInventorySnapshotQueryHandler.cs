using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.GetStockCountInventorySnapshot
{
    public sealed class GetStockCountInventorySnapshotQueryHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountRepository _stockCounts;
        private readonly IInventoryRepository _inventories;
        private readonly IProductRepository _products;
        private readonly IWarehouseRepository _warehouses;

        public GetStockCountInventorySnapshotQueryHandler(
            ICurrentUser currentUser,
            IStockCountRepository stockCounts,
            IInventoryRepository inventories,
            IProductRepository products,
            IWarehouseRepository warehouses)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);
            ArgumentNullException.ThrowIfNull(inventories);
            ArgumentNullException.ThrowIfNull(products);
            ArgumentNullException.ThrowIfNull(warehouses);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
            _inventories = inventories;
            _products = products;
            _warehouses = warehouses;
        }

        public async Task<GetStockCountInventorySnapshotResult> HandleAsync(
            GetStockCountInventorySnapshotQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();

            if (_currentUser.UserId is null ||
                _currentUser.UserId == Guid.Empty)
            {
                throw new AuthenticationRequiredException();
            }

            if (!await _currentUser.HasPermissionAsync(
                StockFlowPolicies.StockCountsManage,
                cancellationToken))
            {
                throw new PermissionDeniedException();
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (query.StockCountId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(query.StockCountId),
                    "Stock count ID must not be empty.");
            }

            if (query.InventoryId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(query.InventoryId),
                    "Inventory ID must not be empty.");
            }

            var (stockCount, countVersion) =
                await _stockCounts.GetByIdAsync(
                    query.StockCountId,
                    cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Stock count", query.StockCountId);

            if (stockCount.Status != StockCountStatus.Draft)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "Snapshots can only be obtained for Draft stock counts.");
            }

            var (inventory, inventoryVersion) =
                await _inventories.GetByIdWithVersionAsync(
                    query.InventoryId,
                    cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Inventory", query.InventoryId);

            if (inventory.WarehouseId != stockCount.WarehouseId)
            {
                throw new RequestValidationException(
                    nameof(query.InventoryId),
                    "The inventory must belong to the count's warehouse.");
            }

            if (stockCount.Lines.Any(line =>
                line.InventoryId == inventory.Id ||
                line.ProductId == inventory.ProductId))
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "Remove the existing observation before obtaining a new snapshot for this product.");
            }

            var warehouse = await _warehouses.GetByIdAsync(
                stockCount.WarehouseId,
                cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Warehouse", stockCount.WarehouseId);

            var product = await _products.GetByIdAsync(
                inventory.ProductId,
                cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Product", inventory.ProductId);

            if (!warehouse.IsActive || !product.IsActive)
            {
                throw new BusinessRuleException(
                    "Snapshots require an active product and warehouse.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            return new GetStockCountInventorySnapshotResult(
                stockCount.Id,
                countVersion,
                inventory.Id,
                product.Id,
                product.Sku,
                product.Name,
                warehouse.Id,
                inventory.QuantityOnHand,
                inventory.QuantityReserved,
                inventoryVersion);
        }
    }
}
