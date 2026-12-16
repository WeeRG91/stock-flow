using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Tests;

public sealed class StockMovementReservationSourceTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_PreservesFulfilledReservationAndOptionalActor(bool knownActor)
    {
        var reservationId = Guid.NewGuid();
        Guid? actor = knownActor ? Guid.NewGuid() : null;
        var movement = new StockMovement(Guid.NewGuid(), -5, StockMovementType.Removal,
            "Reserved stock fulfilled", OccurredAt, actorUserId: actor, stockReservationId: reservationId);

        Assert.Equal(reservationId, movement.StockReservationId);
        Assert.Equal(actor, movement.ActorUserId);
        Assert.Equal(-5, movement.QuantityChange);
        Assert.Null(movement.GoodsReceiptId);
        Assert.Null(movement.TransferId);
        Assert.Null(movement.TransferReceiptId);
        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_OmittedOrNullReservationSourceRemainsUnknown(StockMovementType type, int quantity)
    {
        var omitted = new StockMovement(Guid.NewGuid(), quantity, type, "Historical movement", OccurredAt);
        var explicitNull = new StockMovement(Guid.NewGuid(), quantity, type,
            "Historical movement", OccurredAt, stockReservationId: null);
        Assert.Null(omitted.StockReservationId);
        Assert.Null(explicitNull.StockReservationId);
    }

    [Fact]
    public void Constructor_RejectsEmptyReservationIdentifier()
    {
        Assert.Throws<ArgumentException>("stockReservationId", () => new StockMovement(
            Guid.NewGuid(), -5, StockMovementType.Removal, "Fulfillment", OccurredAt,
            stockReservationId: Guid.Empty));
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_RejectsReservationOnNonRemovalMovement(StockMovementType type, int quantity)
    {
        Assert.Throws<ArgumentException>("type", () => new StockMovement(
            Guid.NewGuid(), quantity, type, "Incorrect fulfillment type", OccurredAt,
            stockReservationId: Guid.NewGuid()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Constructor_FulfillmentRequiresNegativeQuantity(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>("quantityChange", () => new StockMovement(
            Guid.NewGuid(), quantity, StockMovementType.Removal, "Fulfillment", OccurredAt,
            stockReservationId: Guid.NewGuid()));
    }

    [Theory]
    [InlineData("transfer")]
    [InlineData("transferReceipt")]
    [InlineData("goodsReceipt")]
    [InlineData("stockCount")]
    public void Constructor_RejectsReservationCombinedWithAnotherSource(string otherSource)
    {
        var error = Assert.Throws<ArgumentException>(() => new StockMovement(
            Guid.NewGuid(), -5, StockMovementType.Removal, "Ambiguous fulfillment", OccurredAt,
            stockCountId: otherSource == "stockCount" ? Guid.NewGuid() : null,
            stockCountLineId: otherSource == "stockCount" ? Guid.NewGuid() : null,
            goodsReceiptId: otherSource == "goodsReceipt" ? Guid.NewGuid() : null,
            transferId: otherSource == "transfer" ? Guid.NewGuid() : null,
            transferReceiptId: otherSource == "transferReceipt" ? Guid.NewGuid() : null,
            stockReservationId: Guid.NewGuid()));

        // Transfer dispatch and reservation fulfillment both permit Removal;
        // their combination must be rejected specifically by source exclusivity.
        if (otherSource == "transfer")
            Assert.Contains("multiple source operations", error.Message);
    }

    [Fact]
    public void ReservationSourceIdentifier_HasNoSetter()
    {
        var property = typeof(StockMovement).GetProperty(nameof(StockMovement.StockReservationId));
        Assert.NotNull(property);
        Assert.Null(property.SetMethod);
    }
}
