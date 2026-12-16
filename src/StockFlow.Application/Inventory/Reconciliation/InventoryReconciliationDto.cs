namespace StockFlow.Application.Inventory.Reconciliation
{
    public sealed record InventoryReconciliationDto(
        Guid InventoryId,
        Guid ProductId,
        string ProductName,
        string Sku,
        Guid WarehouseId,
        string WarehouseName,
        string WarehouseCode,
        int QuantityOnHand,
        int QuantityReserved,
        long ActiveReservationQuantity,
        long RecordedMovementCount,
        long RecordedMovementQuantityChange)
    {
        public long QuantityAvailable =>
            (long)QuantityOnHand - QuantityReserved;

        public long ReservationDifference =>
            (long)QuantityReserved - ActiveReservationQuantity;

        public ReconciliationStatus ReservationStatus =>
            ReservationDifference == 0
                ? ReconciliationStatus.Match
                : ReconciliationStatus.Mismatch;

        public ReconciliationStatus MovementHistoryStatus =>
            ReconciliationStatus.InsufficientEvidence;
    }
}
