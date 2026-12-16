using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Domain.Tests;

public sealed class InventoryMovementActorTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("receive", 22, 6, 2, StockMovementType.Receipt)]
    [InlineData("remove", 18, 6, -2, StockMovementType.Removal)]
    [InlineData("consume", 18, 4, -2, StockMovementType.Removal)]
    [InlineData("adjustPositive", 22, 6, 2, StockMovementType.Adjustment)]
    [InlineData("adjustNegative", 18, 6, -2, StockMovementType.Adjustment)]
    public void Operation_RecordsActorAndPreservesStockSemantics(
        string operation, int onHand, int reserved, int change, StockMovementType type)
    {
        var inventory = CreateInventory();
        var actorId = Guid.NewGuid();

        Perform(inventory, operation, actorId);

        var movement = Assert.Single(inventory.PendingMovements);
        Assert.Equal(actorId, movement.ActorUserId);
        Assert.Equal(inventory.Id, movement.InventoryId);
        Assert.Equal(change, movement.QuantityChange);
        Assert.Equal(type, movement.Type);
        Assert.Equal(OccurredAt, movement.OccurredAt);
        Assert.Equal("Audited operation", movement.Reason);
        Assert.Equal(onHand, inventory.QuantityOnHand);
        Assert.Equal(reserved, inventory.QuantityReserved);
        Assert.Equal(onHand - reserved, inventory.QuantityAvailable);
    }

    [Theory]
    [InlineData("receive", false)]
    [InlineData("receive", true)]
    [InlineData("remove", false)]
    [InlineData("remove", true)]
    [InlineData("consume", false)]
    [InlineData("consume", true)]
    [InlineData("adjustPositive", false)]
    [InlineData("adjustPositive", true)]
    [InlineData("adjustNegative", false)]
    [InlineData("adjustNegative", true)]
    public void Operation_EmptyActorPreservesBalancesAndExistingPendingMovements(string operation, bool existingPending)
    {
        var inventory = CreateInventory();
        if (existingPending)
            inventory.ReceiveStock(1, "Earlier operation", OccurredAt.AddMinutes(-1), Guid.NewGuid());
        var onHand = inventory.QuantityOnHand;
        var reserved = inventory.QuantityReserved;
        var available = inventory.QuantityAvailable;
        var pending = inventory.PendingMovements.ToArray();

        Assert.Throws<ArgumentException>("actorUserId", () => Perform(inventory, operation, Guid.Empty));

        Assert.Equal(onHand, inventory.QuantityOnHand);
        Assert.Equal(reserved, inventory.QuantityReserved);
        Assert.Equal(available, inventory.QuantityAvailable);
        Assert.Equal(pending.Length, inventory.PendingMovements.Count);
        for (var index = 0; index < pending.Length; index++)
            Assert.Same(pending[index], inventory.PendingMovements[index]);
    }

    [Theory]
    [InlineData("receive")]
    [InlineData("remove")]
    [InlineData("consume")]
    [InlineData("adjustPositive")]
    [InlineData("adjustNegative")]
    public void Operation_OmittedActorRemainsCompatibleWithExistingCallers(string operation)
    {
        var inventory = CreateInventory();
        switch (operation)
        {
            case "receive": inventory.ReceiveStock(2, "Legacy caller", OccurredAt); break;
            case "remove": inventory.RemoveStock(2, "Legacy caller", OccurredAt); break;
            case "consume": inventory.ConsumeReservedStock(2, "Legacy caller", OccurredAt); break;
            case "adjustPositive": inventory.AdjustStock(2, "Legacy caller", OccurredAt); break;
            case "adjustNegative": inventory.AdjustStock(-2, "Legacy caller", OccurredAt); break;
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }

        var movement = Assert.Single(inventory.PendingMovements);
        Assert.Null(movement.ActorUserId);
        Assert.Null(movement.GoodsReceiptId);
        Assert.Null(movement.TransferId);
        Assert.Null(movement.TransferReceiptId);
        Assert.Null(movement.StockReservationId);
    }

    [Fact]
    public void Adjustment_PreservesActorAndStockCountAttributionTogether()
    {
        var inventory = CreateInventory();
        var actorId = Guid.NewGuid();
        var countId = Guid.NewGuid();
        var lineId = Guid.NewGuid();

        inventory.AdjustStock(-2, "Approved count", OccurredAt, countId, lineId, actorUserId: actorId);

        var movement = Assert.Single(inventory.PendingMovements);
        Assert.Equal(actorId, movement.ActorUserId);
        Assert.Equal(countId, movement.StockCountId);
        Assert.Equal(lineId, movement.StockCountLineId);
    }

    private static InventoryEntity CreateInventory()
    {
        var inventory = new InventoryEntity(Guid.NewGuid(), Guid.NewGuid());
        inventory.ReceiveStock(20, "Opening receipt", OccurredAt.AddHours(-1));
        inventory.ReserveStock(6);
        inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(item => item.Id).ToArray());
        return inventory;
    }

    private static void Perform(InventoryEntity inventory, string operation, Guid? actorId)
    {
        switch (operation)
        {
            case "receive": inventory.ReceiveStock(2, "Audited operation", OccurredAt, actorId); break;
            case "remove": inventory.RemoveStock(2, "Audited operation", OccurredAt, actorId); break;
            case "consume": inventory.ConsumeReservedStock(2, "Audited operation", OccurredAt, actorId); break;
            case "adjustPositive": inventory.AdjustStock(2, "Audited operation", OccurredAt, actorUserId: actorId); break;
            case "adjustNegative": inventory.AdjustStock(-2, "Audited operation", OccurredAt, actorUserId: actorId); break;
            default: throw new ArgumentOutOfRangeException(nameof(operation));
        }
    }
}
