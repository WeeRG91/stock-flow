using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;

namespace StockFlow.Application.StockCounts.GetStockCounts
{
    public sealed class GetStockCountsQueryHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IStockCountReadService _stockCounts;

        public GetStockCountsQueryHandler(
            ICurrentUser currentUser,
            IStockCountReadService stockCounts)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(stockCounts);

            _currentUser = currentUser;
            _stockCounts = stockCounts;
        }

        public async Task<GetStockCountsResult> HandleAsync(
            GetStockCountsQuery query,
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
            ValidateQuery(query);

            var search = string.IsNullOrWhiteSpace(query.Search)
                ? null
                : query.Search.Trim();

            return await _stockCounts.GetPageAsync(
                query.PageNumber,
                query.PageSize,
                query.Status,
                search,
                query.WarehouseId,
                cancellationToken);
        }

        private static void ValidateQuery(GetStockCountsQuery query)
        {
            if (query.PageNumber < 1)
            {
                throw new RequestValidationException(
                    nameof(query.PageNumber),
                    "Page number must be at least 1.");
            }

            if (query.PageSize is < 1 or > 100)
            {
                throw new RequestValidationException(
                    nameof(query.PageSize),
                    "Page size must be between 1 and 100.");
            }

            if (query.Status is { } status && !Enum.IsDefined(status))
            {
                throw new RequestValidationException(
                    nameof(query.Status),
                    "Select a valid stock count status.");
            }

            if (query.WarehouseId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(query.WarehouseId),
                    "Warehouse ID must not be empty.");
            }

            var offset = ((long)query.PageNumber - 1) * query.PageSize;

            if (offset > int.MaxValue)
            {
                throw new RequestValidationException(
                    nameof(query.PageNumber),
                    "The requested page is beyond the supported range.");
            }
        }
    }
}
