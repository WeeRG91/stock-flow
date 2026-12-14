using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Abstractions.Time;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.SubmitStockCount
{
    public sealed class SubmitStockCountCommandHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountRepository _stockCounts;
        private readonly IInventoryRepository _inventories;
        private readonly IClock _clock;

        public SubmitStockCountCommandHandler(
            ICurrentUser currentUser,
            IStockCountRepository stockCounts,
            IInventoryRepository inventories,
            IClock clock)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);
            ArgumentNullException.ThrowIfNull(inventories);
            ArgumentNullException.ThrowIfNull(clock);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
            _inventories = inventories;
            _clock = clock;
        }

        public async Task HandleAsync(
            SubmitStockCountCommand command,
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
                StockFlowPolicies.StockCountsSubmit,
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

            var (stockCount, version) = await _stockCounts.GetByIdAsync(
                command.StockCountId, cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Stock count", command.StockCountId);

            if (version != command.ExpectedVersion ||
                stockCount.Status != StockCountStatus.Draft)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "The count changed or is no longer Draft. Reload it.");
            }

            if (stockCount.Lines.Count == 0)
            {
                throw new BusinessRuleException(
                    "A stock count needs at least one observation before submission.");
            }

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
                        "Inventory changed after an observation. Recount the affected Draft observation before submitting.");
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            stockCount.Submit(_clock.UtcNow, userId.Value);

            await _stockCounts.SaveSubmissionAsync(
                stockCount,
                cancellationToken);
        }
    }
}
