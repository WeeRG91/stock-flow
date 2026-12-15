using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;

namespace StockFlow.Application.StockCounts.GetStockCountById
{
    public sealed class GetStockCountByIdQueryHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountReadService _stockCounts;

        public GetStockCountByIdQueryHandler(
            ICurrentUser currentUser,
            IStockCountReadService stockCounts)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
        }

        public async Task<StockCountDetailsDto> HandleAsync(
            GetStockCountByIdQuery query,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(query);
            cancellationToken.ThrowIfCancellationRequested();

            var userId = _currentUser.UserId;

            if (userId is null || userId == Guid.Empty)
            {
                throw new AuthenticationRequiredException();
            }

            if (!await _currentUser.HasPermissionAsync(
                StockFlowPolicies.StockCountsRead,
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

            var details = await _stockCounts.GetByIdAsync(
                query.StockCountId,
                cancellationToken);

            return details
                ?? throw new ResourceNotFoundException(
                    "Stock count", query.StockCountId);
        }
    }
}
