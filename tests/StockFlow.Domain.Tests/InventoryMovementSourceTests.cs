using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Domain.Tests;

public sealed class InventoryMovementSourceTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("goodsReceipt", true)]
    [InlineData("goodsReceipt", false)]
    [InlineData("transferReceipt", true)]
    [InlineData("transferReceipt", false)]
    [InlineData("dispatch", true)]
    [InlineData("dispatch", false)]
    [InlineData("fulfillment", true)]
    [InlineData("fulfillment", false)]
    public void Operation_PreservesSourceAndActorWithCorrectBalances(string operation, bool knownActor)
    {
        var inventory = CreateInventory();
        var sourceId = Guid.NewGuid();
        Guid? actorId = knownActor ? Guid.NewGuid() : null;

        Perform(inventory, operation, sourceId, actorId);

        var movement = Assert.Single(inventory.PendingMovements);
        Assert.Equal(actorId, movement.ActorUserId);
        Assert.Equal(operation == "goodsReceipt" ? sourceId : (Guid?)null, movement.GoodsReceiptId);
        Assert.Equal(operation == "transferReceipt" ? sourceId : (Guid?)null, movement.TransferReceiptId);
        Assert.Equal(operation == "dispatch" ? sourceId : (Guid?)null, movement.TransferId);
        Assert.Equal(operation == "fulfillment" ? sourceId : (Guid?)null, movement.StockReservationId);
        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
        var receipt = operation is "goodsReceipt" or "transferReceipt";
        Assert.Equal(receipt ? 2 : -2, movement.QuantityChange);
        Assert.Equal(receipt ? 22 : 18, inventory.QuantityOnHand);
        Assert.Equal(operation == "fulfillment" ? 4 : 6, inventory.QuantityReserved);
        Assert.Equal(inventory.QuantityOnHand - inventory.QuantityReserved, inventory.QuantityAvailable);
        Assert.Equal(OccurredAt, movement.OccurredAt);
        Assert.Equal("Audited operation", movement.Reason);
    }

    [Theory]
    [InlineData("goodsReceipt", false, "goodsReceiptId")]
    [InlineData("goodsReceipt", true, "goodsReceiptId")]
    [InlineData("transferReceipt", false, "transferReceiptId")]
    [InlineData("transferReceipt", true, "transferReceiptId")]
    [InlineData("dispatch", false, "transferId")]
    [InlineData("dispatch", true, "transferId")]
    [InlineData("fulfillment", false, "stockReservationId")]
    [InlineData("fulfillment", true, "stockReservationId")]
    public void Operation_InvalidSourcePreservesBalancesAndPendingMovements(string operation, bool pending, string parameter)
    {
        var inventory = CreateInventory();
        if (pending) inventory.ReceiveStock(1, "Earlier operation", OccurredAt.AddMinutes(-1));
        var originalOnHand = inventory.QuantityOnHand;
        var originalReserved = inventory.QuantityReserved;
        var originalMovements = inventory.PendingMovements.ToArray();

        Assert.Throws<ArgumentException>(parameter, () => Perform(inventory, operation, Guid.Empty, Guid.NewGuid()));

        Assert.Equal(originalOnHand, inventory.QuantityOnHand);
        Assert.Equal(originalReserved, inventory.QuantityReserved);
        Assert.Equal(originalMovements, inventory.PendingMovements.ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Receive_ConflictingReceiptSourcesPreserveBalancesAndPendingMovements(bool pending)
    {
        var inventory = CreateInventory();
        if (pending) inventory.ReceiveStock(1, "Earlier operation", OccurredAt.AddMinutes(-1));
        var originalOnHand = inventory.QuantityOnHand;
        var originalMovements = inventory.PendingMovements.ToArray();

        var error = Assert.Throws<ArgumentException>(() => inventory.ReceiveStock(2, "Ambiguous receipt", OccurredAt,
            actorUserId: Guid.NewGuid(), goodsReceiptId: Guid.NewGuid(), transferReceiptId: Guid.NewGuid()));

        Assert.Contains("multiple source operations", error.Message);
        Assert.Equal(originalOnHand, inventory.QuantityOnHand);
        Assert.Equal(6, inventory.QuantityReserved);
        Assert.Equal(originalMovements, inventory.PendingMovements.ToArray());
    }

    private static InventoryEntity CreateInventory()
    {
        var inventory = new InventoryEntity(Guid.NewGuid(), Guid.NewGuid());
        inventory.ReceiveStock(20, "Opening receipt", OccurredAt.AddHours(-1));
        inventory.ReserveStock(6);
        inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(item => item.Id).ToArray());
        return inventory;
    }

    private static void Perform(InventoryEntity inventory, string operation, Guid sourceId, Guid? actorId)
    {
        switch (operation)
        {
            case "goodsReceipt":
                inventory.ReceiveStock(2, "Audited operation", OccurredAt,
                    actorUserId: actorId, goodsReceiptId: sourceId);
                break;
            case "transferReceipt":
                inventory.ReceiveStock(2, "Audited operation", OccurredAt,
                    actorUserId: actorId, transferReceiptId: sourceId);
                break;
            case "dispatch":
                inventory.RemoveStock(2, "Audited operation", OccurredAt,
                    actorUserId: actorId, transferId: sourceId);
                break;
            case "fulfillment":
                inventory.ConsumeReservedStock(2, "Audited operation", OccurredAt,
                    actorUserId: actorId, stockReservationId: sourceId);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }
}
