using StockFlow.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace StockFlow.API.Contracts.Inventory
{
    public sealed class GetInventoryMovementsRequest
    {
        [Range(1, int.MaxValue)]
        public int PageNumber { get; init; } = 1;

        [Range(1, 100)]
        public int PageSize { get; init; } = 20;

        public Guid? ProductId { get; init; }

        public Guid? WarehouseId { get; init; }

        public StockMovementType? Type { get; init; }

        public DateTimeOffset? From { get; init; }

        public DateTimeOffset? To { get; init; }
    }
}
