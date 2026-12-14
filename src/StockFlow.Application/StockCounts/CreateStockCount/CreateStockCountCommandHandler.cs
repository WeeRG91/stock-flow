using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Abstractions.Time;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;

namespace StockFlow.Application.StockCounts.CreateStockCount
{
    public sealed class CreateStockCountCommandHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IWarehouseRepository _warehouses;
        private readonly IStockCountRepository _stockCounts;
        private readonly IClock _clock;

        public CreateStockCountCommandHandler(
            ICurrentUser currentUser,
            IWarehouseRepository warehouses,
            IStockCountRepository stockCounts,
            IClock clock)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(warehouses);
            ArgumentNullException.ThrowIfNull(stockCounts);
            ArgumentNullException.ThrowIfNull(clock);

            _currentUser = currentUser;
            _warehouses = warehouses;
            _stockCounts = stockCounts;
            _clock = clock;
        }

        public async Task<CreateStockCountResult> HandleAsync(
            CreateStockCountCommand command,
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

            if (command.WarehouseId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(command.WarehouseId),
                    "Warehouse ID must not be empty.");
            }

            if (string.IsNullOrWhiteSpace(command.Reference))
            {
                throw new RequestValidationException(
                    nameof(command.Reference),
                    "Reference must not be empty.");
            }

            var warehouse = await _warehouses.GetByIdAsync(
                command.WarehouseId,
                cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Warehouse",
                    command.WarehouseId);

            if (!warehouse.IsActive)
            {
                throw new BusinessRuleException(
                    "Cannot create a stock count for an inactive warehouse.");
            }

            cancellationToken.ThrowIfCancellationRequested();

            var stockCount = new StockCount(
                warehouse.Id,
                warehouse.Code,
                warehouse.Name,
                command.Reference,
                _clock.UtcNow,
                userId.Value);

            await _stockCounts.SaveDraftAsync(
                stockCount,
                cancellationToken);

            return new CreateStockCountResult(
                stockCount.Id,
                stockCount.WarehouseId,
                stockCount.Reference,
                stockCount.Status,
                stockCount.CreatedAt,
                stockCount.CreatedByUserId);
        }
    }
}
