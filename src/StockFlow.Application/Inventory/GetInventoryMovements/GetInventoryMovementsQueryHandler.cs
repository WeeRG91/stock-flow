using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;

namespace StockFlow.Application.Inventory.GetInventoryMovements
{
    public sealed class GetInventoryMovementsQueryHandler
    {
        private readonly ICurrentUser _currentUser;
        private readonly IInventoryMovementReadService _movements;

        public GetInventoryMovementsQueryHandler(
            ICurrentUser currentUser,
            IInventoryMovementReadService movements)
        {
            ArgumentNullException.ThrowIfNull(currentUser);
            ArgumentNullException.ThrowIfNull(movements);

            _currentUser = currentUser;
            _movements = movements;
        }

        public async Task<GetInventoryMovementsResult> HandleAsync(
            GetInventoryMovementsQuery query,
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

            return await _movements.GetPageAsync(
                query.PageNumber,
                query.PageSize,
                query.ProductId,
                query.WarehouseId,
                query.Type,
                query.From,
                query.To,
                cancellationToken);
        }

        private static void ValidateQuery(GetInventoryMovementsQuery query)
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

            if (query.Type is { } type && !Enum.IsDefined(type))
            {
                throw new RequestValidationException(
                    nameof(query.Type),
                    "Select a valid movement type.");
            }

            if (query.From is { } from &&
                (from == default || from.Offset != TimeSpan.Zero))
            {
                throw new RequestValidationException(
                    nameof(query.From),
                    "From must be a non-default UTC timestamp.");
            }

            if (query.To is { } to &&
                (to == default || to.Offset != TimeSpan.Zero))
            {
                throw new RequestValidationException(
                    nameof(query.To),
                    "To must be a non-default UTC timestamp.");
            }

            if (query.From is { } start &&
                query.To is { } end &&
                start >= end)
            {
                throw new RequestValidationException(
                    nameof(query.To),
                    "To must be later than From.");
            }
        }
    }
}
