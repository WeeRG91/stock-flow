using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;

namespace StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation
{
    public sealed class GetInventoryReconciliationQueryHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IInventoryReconciliationReadService _reader;

        public GetInventoryReconciliationQueryHandler(
            ICurrentUser currentUser,
            IInventoryReconciliationReadService reader)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(reader);

            _currentUser = currentUser;
            _reader = reader;
        }

        public async Task<GetInventoryReconciliationResult> HandleAsync(
            GetInventoryReconciliationQuery query,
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
                StockFlowPolicies.InventoryRead,
                cancellationToken))
            {
                throw new PermissionDeniedException();
            }

            cancellationToken.ThrowIfCancellationRequested();
            ValidateQuery(query);

            return await _reader.GetPageAsync(
                query.PageNumber,
                query.PageSize,
                query.ProductId,
                query.WarehouseId,
                cancellationToken);
        }

        private static void ValidateQuery(
            GetInventoryReconciliationQuery query)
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

            var offset = ((long)query.PageNumber - 1) * query.PageSize;

            if (offset > int.MaxValue)
            {
                throw new RequestValidationException(
                    nameof(query.PageNumber),
                    "The requested page is beyond the supported range.");
            }

            if (query.ProductId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(query.ProductId),
                    "Product ID must not be empty.");
            }

            if (query.WarehouseId == Guid.Empty)
            {
                throw new RequestValidationException(
                    nameof(query.WarehouseId),
                    "Warehouse ID must not be empty.");
            }
        }
    }
}
