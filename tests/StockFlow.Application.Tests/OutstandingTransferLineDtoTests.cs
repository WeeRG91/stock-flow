using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;

namespace StockFlow.Application.Tests;

public sealed class OutstandingTransferLineDtoTests
{
    [Theory]
    [InlineData(10, 0, 10L)]
    [InlineData(10, 4, 6L)]
    [InlineData(10, 10, 0L)]
    [InlineData(0, 0, 0L)]
    [InlineData(int.MaxValue, 0, 2147483647L)]
    [InlineData(int.MaxValue, int.MaxValue - 1, 1L)]
    public void InTransitQuantity_IsDispatchedMinusReceived(int dispatched, int received, long expected)
    {
        var item = new OutstandingTransferLineDto(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "CHAIR", "Chair",
            Guid.NewGuid(), "BRU", "Brussels", Guid.NewGuid(), "LIE", "Liege",
            dispatched, received, null, null);

        Assert.Equal(expected, item.InTransitQuantity);
        Assert.Equal(dispatched, item.DispatchedQuantity);
        Assert.Equal(received, item.ReceivedQuantity);
        Assert.Null(item.DispatchedAt);
        Assert.Null(item.DispatchedByUserId);
        // This is a transfer-line quantity, not a destination on-hand balance.
    }
}
