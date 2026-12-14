using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Abstractions.Time;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts.RejectStockCount
{
    public sealed class RejectStockCountCommandHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountRepository _stockCounts;
        private readonly IClock _clock;

        public RejectStockCountCommandHandler(
            ICurrentUser currentUser,
            IStockCountRepository stockCounts,
            IClock clock)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);
            ArgumentNullException.ThrowIfNull(clock);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
            _clock = clock;
        }

        public async Task HandleAsync(
            RejectStockCountCommand command,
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
                StockFlowPolicies.StockCountsReview,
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

            if (string.IsNullOrWhiteSpace(command.Reason))
            {
                throw new RequestValidationException(
                    nameof(command.Reason),
                    "Review reason must not be empty.");
            }

            var (stockCount, version) =
                await _stockCounts.GetByIdAsync(
                    command.StockCountId,
                    cancellationToken)
                ?? throw new ResourceNotFoundException(
                    "Stock count", command.StockCountId);

            if (version != command.ExpectedVersion ||
                stockCount.Status != StockCountStatus.Submitted)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "The count changed or is no longer Submitted. Reload it.");
            }

            if (userId == stockCount.SubmittedByUserId ||
                stockCount.Lines.Any(
                    line => line.CountedByUserId == userId.Value))
            {
                throw new PermissionDeniedException();
            }

            cancellationToken.ThrowIfCancellationRequested();

            stockCount.Reject(
                _clock.UtcNow,
                userId.Value,
                command.Reason);

            await _stockCounts.SaveReviewAsync(
                stockCount,
                cancellationToken);
        }
    }
}