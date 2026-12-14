using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Entities
{
    public class StockMovement
    {
        public Guid Id { get; }
        public Guid InventoryId { get; }
        public int QuantityChange { get; }
        public StockMovementType Type { get; }
        public string Reason { get; }
        public DateTimeOffset OccurredAt { get; }
        public Guid? StockCountId { get; }
        public Guid? StockCountLineId { get; }

        public StockMovement(
            Guid inventoryId,
            int quantityChange,
            StockMovementType type,
            string reason,
            DateTimeOffset occurredAt,
            Guid? stockCountId = null,
            Guid? stockCountLineId = null)
        {
            if (inventoryId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Inventory ID must not be empty.",
                    nameof(inventoryId));
            }

            if (!Enum.IsDefined(type))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(type),
                    "Movement type must be a defined value.");
            }

            if (quantityChange == 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(quantityChange),
                    "Quantity change must not be zero.");
            }

            if (type == StockMovementType.Receipt && quantityChange < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(quantityChange),
                    "Receipt quantity must be positive.");
            }

            if (type == StockMovementType.Removal && quantityChange > 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(quantityChange),
                    "Removal quantity must be negative.");
            }

            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException(
                "Reason must not be empty or whitespace.",
                nameof(reason));
            }

            if (occurredAt == default(DateTimeOffset))
            {
                throw new ArgumentOutOfRangeException(
                   nameof(occurredAt),
                   "Occurrence timestamp must not be the default value.");
            }

            if (stockCountId.HasValue != stockCountLineId.HasValue)
            {
                throw new ArgumentException(
                    "Stock count and stock count line IDs must be supplied together.");
            }

            if (stockCountId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Stock count ID must not be empty.",
                    nameof(stockCountId));
            }

            if (stockCountLineId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Stock count line ID must not be empty.",
                    nameof(stockCountLineId));
            }

            if (stockCountId.HasValue && type != StockMovementType.Adjustment)
            {
                throw new ArgumentException(
                    "Only Adjustment movements can reference a stock count.",
                    nameof(type));
            }

            Id = Guid.NewGuid();
            InventoryId = inventoryId;
            QuantityChange = quantityChange;
            Type = type;
            Reason = reason;
            OccurredAt = occurredAt;
            StockCountId = stockCountId;
            StockCountLineId = stockCountLineId;
        }
    }
}
