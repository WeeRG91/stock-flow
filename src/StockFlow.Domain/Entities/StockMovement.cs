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
        public Guid? ActorUserId { get; }
        public Guid? GoodsReceiptId { get; }
        public Guid? TransferId { get; }
        public Guid? TransferReceiptId { get; }
        public Guid? StockReservationId { get; }

        public StockMovement(
            Guid inventoryId,
            int quantityChange,
            StockMovementType type,
            string reason,
            DateTimeOffset occurredAt,
            Guid? stockCountId = null,
            Guid? stockCountLineId = null,
            Guid? actorUserId = null,
            Guid? goodsReceiptId = null,
            Guid? transferId = null,
            Guid? transferReceiptId = null,
            Guid? stockReservationId = null)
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

            if (actorUserId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Actor user ID must not be empty.",
                    nameof(actorUserId));
            }

            if (goodsReceiptId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Goods receipt ID must not be empty.",
                    nameof(goodsReceiptId));
            }

            if (goodsReceiptId.HasValue && type != StockMovementType.Receipt)
            {
                throw new ArgumentException(
                    "Only Receipt movements can reference a goods receipt.",
                    nameof(type));
            }

            if (transferId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Transfer ID must not be empty.",
                    nameof(transferId));
            }

            if (transferReceiptId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Transfer receipt ID must not be empty.",
                    nameof(transferReceiptId));
            }

            if (transferId.HasValue && type != StockMovementType.Removal)
            {
                throw new ArgumentException(
                    "Only Removal movements can reference a transfer dispatch.",
                    nameof(type));
            }

            if (transferReceiptId.HasValue && type != StockMovementType.Receipt)
            {
                throw new ArgumentException(
                    "Only Receipt movements can reference a transfer receipt.",
                    nameof(type));
            }

            if (stockReservationId == Guid.Empty)
            {
                throw new ArgumentException(
                    "Stock reservation ID must not be empty.",
                    nameof(stockReservationId));
            }

            if (stockReservationId.HasValue && type != StockMovementType.Removal)
            {
                throw new ArgumentException(
                    "Only Removal movements can reference a reservation fulfillment.",
                    nameof(type));
            }

            var sourceCount = new[]
            {
                stockCountId,
                goodsReceiptId,
                transferId,
                transferReceiptId,
                stockReservationId
            }.Count(sourceId => sourceId.HasValue);

            if (sourceCount > 1)
            {
                throw new ArgumentException(
                    "A movement cannot reference multiple source operations.");
            }

            Id = Guid.NewGuid();
            InventoryId = inventoryId;
            QuantityChange = quantityChange;
            Type = type;
            Reason = reason;
            OccurredAt = occurredAt;
            StockCountId = stockCountId;
            StockCountLineId = stockCountLineId;
            ActorUserId = actorUserId;
            GoodsReceiptId = goodsReceiptId;
            TransferId = transferId;
            TransferReceiptId = transferReceiptId;
            StockReservationId = stockReservationId;
        }
    }
}
