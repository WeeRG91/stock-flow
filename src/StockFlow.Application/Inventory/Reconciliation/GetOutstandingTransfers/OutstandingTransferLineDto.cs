namespace StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers
{
    public sealed record OutstandingTransferLineDto(
        Guid TransferId,
        Guid TransferLineId,
        Guid ProductId,
        string ProductSku,
        string ProductName,
        Guid SourceWarehouseId,
        string SourceWarehouseCode,
        string SourceWarehouseName,
        Guid DestinationWarehouseId,
        string DestinationWarehouseCode,
        string DestinationWarehouseName,
        int DispatchedQuantity,
        int ReceivedQuantity,
        DateTimeOffset? DispatchedAt,
        Guid? DispatchedByUserId)
    {
        public long InTransitQuantity =>
            (long)DispatchedQuantity - ReceivedQuantity;
    }
}
