using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.RemoveStockCountLine
{
    public sealed class RemoveStockCountLineCommandHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountRepository _stockCounts;

        public RemoveStockCountLineCommandHandler(
            ICurrentUser currentUser,
            IStockCountRepository stockCounts)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
        }

        public async Task HandleAsync(
            RemoveStockCountLineCommand command,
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

            if (command.StockCountLineId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(command.StockCountLineId),
                    "Stock count line ID must not be empty.");
            }

            var (stockCount, version) =
                await _stockCounts.GetByIdAsync(
                    command.StockCountId,
                    cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Stock count", command.StockCountId);

            if (version != command.ExpectedVersion ||
                stockCount.Status != StockCountStatus.Draft)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "The count changed or is no longer Draft. Reload it.");
            }

            if (!stockCount.Lines.Any(
                line => line.Id == command.StockCountLineId))
            {
                throw new ResourceNotFoundException(
                    "Stock count line",
                    command.StockCountLineId);
            }

            cancellationToken.ThrowIfCancellationRequested();

            stockCount.RemoveLine(command.StockCountLineId);

            await _stockCounts.SaveDraftAsync(
                stockCount,
                cancellationToken);
        }
    }
}
