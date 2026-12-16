using StockFlow.Domain.Enums;

namespace StockFlow.Application.Inventory.GetInventoryMovements
{
    public sealed record InventoryMovementDto(
        Guid Id,
        Guid InventoryId,
        Guid ProductId,
        string ProductName,
        string Sku,
        Guid WarehouseId,
        string WarehouseName,
        string WarehouseCode,
        int QuantityChange,
        StockMovementType Type,
        string Reason,
        DateTimeOffset OccurredAt,
        Guid? StockCountId,
        Guid? StockCountLineId,
        Guid? ActorUserId,
        Guid? GoodsReceiptId,
        Guid? PurchaseOrderId,
        Guid? TransferId,
        Guid? TransferReceiptId,
        Guid? StockReservationId);
}
