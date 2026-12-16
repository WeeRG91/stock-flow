namespace StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers
{
    public sealed record GetOutstandingTransfersResult(
        IReadOnlyList<OutstandingTransferLineDto> Items,
        int PageNumber,
        int PageSize,
        int TotalCount);
}
