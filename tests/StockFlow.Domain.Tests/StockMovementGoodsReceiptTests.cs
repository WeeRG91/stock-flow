using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Tests;

public sealed class StockMovementGoodsReceiptTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_PreservesGoodsReceiptAndOptionalActor(bool knownActor)
    {
        var receiptId = Guid.NewGuid();
        Guid? actor = knownActor ? Guid.NewGuid() : null;
        var movement = new StockMovement(Guid.NewGuid(), 5, StockMovementType.Receipt,
            "Goods received", OccurredAt, actorUserId: actor, goodsReceiptId: receiptId);

        Assert.Equal(receiptId, movement.GoodsReceiptId);
        Assert.Equal(actor, movement.ActorUserId);
        Assert.Equal(5, movement.QuantityChange);
        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_ExistingCallersKeepUnknownGoodsReceipt(StockMovementType type, int quantity)
    {
        var omitted = new StockMovement(Guid.NewGuid(), quantity, type, "Earlier operation", OccurredAt);
        var explicitNull = new StockMovement(Guid.NewGuid(), quantity, type,
            "Earlier operation", OccurredAt, goodsReceiptId: null);

        Assert.Null(omitted.GoodsReceiptId);
        Assert.Null(explicitNull.GoodsReceiptId);
    }

    [Fact]
    public void Constructor_RejectsEmptyGoodsReceiptIdentifier()
    {
        Assert.Throws<ArgumentException>("goodsReceiptId", () => new StockMovement(
            Guid.NewGuid(), 5, StockMovementType.Receipt, "Receipt", OccurredAt, goodsReceiptId: Guid.Empty));
    }

    [Theory]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_RejectsGoodsReceiptOnOtherMovementTypes(StockMovementType type, int quantity)
    {
        Assert.Throws<ArgumentException>("type", () => new StockMovement(
            Guid.NewGuid(), quantity, type, "Incorrect source", OccurredAt, goodsReceiptId: Guid.NewGuid()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Constructor_GoodsReceiptStillRequiresPositiveQuantity(int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>("quantityChange", () => new StockMovement(
            Guid.NewGuid(), quantity, StockMovementType.Receipt, "Receipt", OccurredAt,
            goodsReceiptId: Guid.NewGuid()));
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    public void Constructor_RejectsSimultaneousGoodsReceiptAndStockCountSources(StockMovementType type, int quantity)
    {
        // Either source/type validation or exclusivity validation must reject the combination.
        Assert.Throws<ArgumentException>(() => new StockMovement(
            Guid.NewGuid(), quantity, type, "Conflicting sources", OccurredAt,
            stockCountId: Guid.NewGuid(), stockCountLineId: Guid.NewGuid(), goodsReceiptId: Guid.NewGuid()));
    }

    [Fact]
    public void GoodsReceiptIdentifier_HasNoSetter()
    {
        var property = typeof(StockMovement).GetProperty(nameof(StockMovement.GoodsReceiptId));
        Assert.NotNull(property);
        Assert.Null(property.SetMethod);
    }
}
