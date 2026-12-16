using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Notifications;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Abstractions.Time;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.StockCounts.ApplyStockCount
{
    public sealed class ApplyStockCountCommandHandler
    {
        private readonly IInventoryRepository _inventories;
        private readonly IProductRepository _products;
        private readonly IWarehouseRepository _warehouses;
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountRepository _stockCounts;
        private readonly IClock _clock;
        private readonly IInventoryChangeNotifier _notifier;

        public ApplyStockCountCommandHandler(
            IInventoryRepository inventories,
            IProductRepository products,
            IWarehouseRepository warehouses,
            ICurrentUser currentUser,
            IStockCountRepository stockCounts,
            IClock clock,
            IInventoryChangeNotifier notifier)
        {
            ArgumentNullException.ThrowIfNull(inventories);
            ArgumentNullException.ThrowIfNull(products);
            ArgumentNullException.ThrowIfNull(warehouses);
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);
            ArgumentNullException.ThrowIfNull(clock);
            ArgumentNullException.ThrowIfNull(notifier);

            _inventories = inventories;
            _products = products;
            _warehouses = warehouses;
            _currentUser = currentUser;
            _stockCounts = stockCounts;
            _clock = clock;
            _notifier = notifier;
        }

        public async Task<ApplyStockCountResult> HandleAsync(
            ApplyStockCountCommand command,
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
                StockFlowPolicies.StockCountsApply,
                cancellationToken))
            {
                throw new PermissionDeniedException();
            }

            cancellationToken.ThrowIfCancellationRequested();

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

            var (stockCount, version) =
                await _stockCounts.GetByIdAsync(
                    command.StockCountId,
                    cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Stock count", command.StockCountId);

            if (version != command.ExpectedVersion ||
                stockCount.Status != StockCountStatus.Approved)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "The count changed or is no longer Approved. Reload it.");
            }

            var prepared = await PrepareInventoriesAsync(
                stockCount,
                cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();

            var appliedAt = _clock.UtcNow;

            stockCount.MarkApplied(appliedAt, userId.Value);

            var results = new List<AppliedStockCountLineResult>();

            foreach (var (line, inventory) in prepared)
            {
                Guid? movementId = null;

                if (line.Variance != 0)
                {
                    inventory.AdjustStock(
                        line.Variance,
                        $"Physical stock count {stockCount.Id}, observation {line.Id}.",
                        appliedAt,
                        stockCount.Id,
                        line.Id,
                        actorUserId: userId.Value);

                    movementId = inventory.PendingMovements.Single().Id;
                }

                results.Add(new AppliedStockCountLineResult(
                    line.Id,
                    inventory.Id,
                    line.Variance,
                    inventory.QuantityOnHand,
                    inventory.QuantityReserved,
                    inventory.QuantityAvailable,
                    movementId));
            }

            await _stockCounts.SaveApplicationAsync(
                stockCount,
                prepared.Select(item => item.Inventory).ToArray(),
                cancellationToken);

            await _notifier.NotifyAsync(
                new InventoryChanged(),
                cancellationToken);

            return new ApplyStockCountResult(
                stockCount.Id,
                stockCount.Status,
                appliedAt,
                userId.Value,
                results.AsReadOnly());
        }

        private async Task<
            IReadOnlyList<(StockCountLine Line, InventoryEntity Inventory)>>
            PrepareInventoriesAsync(
                StockCount stockCount,
                CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (stockCount.Lines.Count == 0)
            {
                throw new BusinessRuleException(
                    "A stock count needs observations before application.");
            }

            var warehouse = await _warehouses.GetByIdAsync(
                stockCount.WarehouseId,
                cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Warehouse", stockCount.WarehouseId);

            if (!warehouse.IsActive)
            {
                throw new BusinessRuleException(
                    "Cannot apply a stock count in an inactive warehouse.");
            }

            var prepared =
                new List<(StockCountLine Line, InventoryEntity Inventory)>();

            foreach (var line in stockCount.Lines)
            {
                var (inventory, inventoryVersion) =
                    await _inventories.GetByIdWithVersionAsync(
                        line.InventoryId,
                        cancellationToken)
                    ?? throw new ResourceNotFoundException(
                        "Inventory", line.InventoryId);

                if (inventory.WarehouseId != stockCount.WarehouseId ||
                    inventory.ProductId != line.ProductId)
                {
                    throw new StockCountConflictException(
                        stockCount.Id,
                        "An observation no longer matches its inventory.");
                }

                if (!string.Equals(
                        inventoryVersion,
                        line.CapturedInventoryVersion,
                        StringComparison.Ordinal) ||
                    inventory.QuantityOnHand != line.CapturedQuantityOnHand)
                {
                    throw new StockCountConflictException(
                        stockCount.Id,
                        "Inventory changed after an observation. Create a new count session and recount.");
                }

                var product = await _products.GetByIdAsync(
                    line.ProductId,
                    cancellationToken)
                    ?? throw new ResourceNotFoundException(
                        "Product", line.ProductId);

                if (!product.IsActive)
                {
                    throw new BusinessRuleException(
                        "Cannot apply a stock count for an inactive product.");
                }

                if (line.CountedQuantity < inventory.QuantityReserved)
                {
                    throw new StockCountConflictException(
                        stockCount.Id,
                        "Physical stock would fall below reserved stock. Resolve allocations and recount in a new session.");
                }

                if (inventory.PendingMovements.Count != 0)
                {
                    throw new InvalidOperationException(
                        "Count application requires inventories without unrelated pending movements. Discard this scope.");
                }

                prepared.Add((line, inventory));
            }

            return prepared;
        }
    }
}
