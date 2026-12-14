using Microsoft.VisualBasic;
using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Abstractions.Time;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.AddStockCountLine
{
    public sealed class AddStockCountLineCommandHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountRepository _stockCounts;
        private readonly IInventoryRepository _inventories;
        private readonly IProductRepository _products;
        private readonly IWarehouseRepository _warehouses;
        private readonly IClock _clock;

        public AddStockCountLineCommandHandler(
            ICurrentUser currentUser,
            IStockCountRepository stockCounts,
            IInventoryRepository inventories,
            IProductRepository products,
            IWarehouseRepository warehouses,
            IClock clock)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);
            ArgumentNullException.ThrowIfNull(inventories);
            ArgumentNullException.ThrowIfNull(products);
            ArgumentNullException.ThrowIfNull(warehouses);
            ArgumentNullException.ThrowIfNull(clock);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
            _inventories = inventories;
            _products = products;
            _warehouses = warehouses;
            _clock = clock;
        }

        public async Task<AddStockCountLineResult> HandleAsync(
            AddStockCountLineCommand command,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(command);
            cancellationToken.ThrowIfCancellationRequested();

            var userId = _currentUser.UserId;

            if (userId is null || userId == Guid.Empty)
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
            ValidateCommand(command);

            var (stockCount, countVersion) = await _stockCounts.GetByIdAsync(
                command.StockCountId,
                cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Stock count", command.StockCountId);

            if (countVersion != command.ExpectedVersion ||
                stockCount.Status != StockCountStatus.Draft)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "The count changed or is no longer Draft. Reload it.");
            }

            var (inventory, inventoryVersion) =
                await _inventories.GetByIdWithVersionAsync(
                    command.InventoryId,
                    cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Inventory", command.InventoryId);

            if (inventory.WarehouseId != stockCount.WarehouseId)
            {
                throw new RequestValidationException(
                    nameof(command.InventoryId),
                    "The inventory must belong to the count's warehouse.");
            }

            if (!string.Equals(
                inventoryVersion,
                command.ExpectedInventoryVersion,
                StringComparison.Ordinal))
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "Inventory changed after the snapshot. Obtain a fresh snapshot and recount.");
            }

            if (stockCount.Lines.Any(line =>
                line.InventoryId == inventory.Id ||
                line.ProductId == inventory.ProductId))
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "This product already has an observation on the count.");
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
                    "Observations require an active product and warehouse.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var lineId = stockCount.AddLine(
                inventory.Id,
                product.Id,
                product.Sku,
                product.Name,
                inventory.QuantityOnHand,
                command.CountedQuantity,
                inventoryVersion,
                _clock.UtcNow,
                userId.Value,
                command.Notes);

            await _stockCounts.SaveDraftAsync(
                stockCount,
                cancellationToken);

            var line = stockCount.Lines.Single(item => item.Id == lineId);

            return new AddStockCountLineResult(
                stockCount.Id,
                line.Id,
                line.InventoryId,
                line.CapturedQuantityOnHand,
                line.CountedQuantity,
                line.Variance,
                line.CapturedInventoryVersion,
                line.CountedAt,
                line.CountedByUserId);
        }

        private static void ValidateCommand(AddStockCountLineCommand command)
        {
            if (command.StockCountId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(command.StockCountId),
                    "Stock count ID must not be empty.");
            }

            if (command.ExpectedVersion == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(command.ExpectedVersion),
                    "Expected count version must not be empty.");
            }

            if (command.InventoryId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(command.InventoryId),
                    "Inventory ID must not be empty.");
            }

            if (string.IsNullOrWhiteSpace(command.ExpectedInventoryVersion))
            {
                throw new RequestValidationException(
                    nameof(command.ExpectedInventoryVersion),
                    "Expected inventory version must not be empty.");
            }

            if (command.CountedQuantity < 0)
            {
                throw new RequestValidationException(
                    nameof(command.CountedQuantity),
                    "Counted quantity must not be negative.");
            }

            if (string.IsNullOrWhiteSpace(command.Notes))
            {
                throw new RequestValidationException(
                    nameof(command.Notes),
                    "Observation notes must not be empty.");
            }
        }
    }
}
