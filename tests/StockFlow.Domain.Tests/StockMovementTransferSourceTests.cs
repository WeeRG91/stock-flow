using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Tests;

public sealed class StockMovementTransferSourceTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void Constructor_PreservesTransferSourceAndOptionalActor(bool dispatch, bool knownActor)
    {
        var sourceId = Guid.NewGuid();
        Guid? actor = knownActor ? Guid.NewGuid() : null;
        var movement = new StockMovement(Guid.NewGuid(), dispatch ? -5 : 5,
            dispatch ? StockMovementType.Removal : StockMovementType.Receipt, "Transfer operation", OccurredAt,
            actorUserId: actor, transferId: dispatch ? sourceId : null,
            transferReceiptId: dispatch ? null : sourceId);

        Assert.Equal(dispatch ? sourceId : (Guid?)null, movement.TransferId);
        Assert.Equal(dispatch ? null : (Guid?)sourceId, movement.TransferReceiptId);
        Assert.Equal(actor, movement.ActorUserId);
        Assert.Null(movement.GoodsReceiptId);
        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
    }

    [Theory]
    [InlineData(true, "transferId")]
    [InlineData(false, "transferReceiptId")]
    public void Constructor_RejectsEmptyTransferSource(bool dispatch, string parameter)
    {
        Assert.Throws<ArgumentException>(parameter, () => new StockMovement(Guid.NewGuid(), dispatch ? -5 : 5,
            dispatch ? StockMovementType.Removal : StockMovementType.Receipt, "Transfer", OccurredAt,
            transferId: dispatch ? Guid.Empty : null, transferReceiptId: dispatch ? null : Guid.Empty));
    }

    [Theory]
    [InlineData(true, StockMovementType.Receipt, 5)]
    [InlineData(true, StockMovementType.Adjustment, 5)]
    [InlineData(true, StockMovementType.Adjustment, -5)]
    [InlineData(false, StockMovementType.Removal, -5)]
    [InlineData(false, StockMovementType.Adjustment, 5)]
    [InlineData(false, StockMovementType.Adjustment, -5)]
    public void Constructor_RejectsIncorrectMovementType(bool dispatch, StockMovementType type, int quantity)
    {
        Assert.Throws<ArgumentException>("type", () => new StockMovement(Guid.NewGuid(), quantity, type,
            "Incorrect source type", OccurredAt, transferId: dispatch ? Guid.NewGuid() : null,
            transferReceiptId: dispatch ? null : Guid.NewGuid()));
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(true, 5)]
    [InlineData(false, 0)]
    [InlineData(false, -5)]
    public void Constructor_TransferSourcesPreserveQuantityRules(bool dispatch, int quantity)
    {
        Assert.Throws<ArgumentOutOfRangeException>("quantityChange", () => new StockMovement(Guid.NewGuid(), quantity,
            dispatch ? StockMovementType.Removal : StockMovementType.Receipt, "Transfer", OccurredAt,
            transferId: dispatch ? Guid.NewGuid() : null, transferReceiptId: dispatch ? null : Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_RejectsTwoReceiptSourcesEvenThoughBothAllowReceiptMovements()
    {
        var error = Assert.Throws<ArgumentException>(() => new StockMovement(Guid.NewGuid(), 5,
            StockMovementType.Receipt, "Ambiguous receipt", OccurredAt,
            goodsReceiptId: Guid.NewGuid(), transferReceiptId: Guid.NewGuid()));

        Assert.Contains("multiple source operations", error.Message);
    }

    [Theory]
    [InlineData("dispatchAndReceipt")]
    [InlineData("dispatchAndGoodsReceipt")]
    [InlineData("dispatchAndCount")]
    [InlineData("receiptAndCount")]
    public void Constructor_RejectsOtherConflictingSourceCombinations(string combination)
    {
        var count = combination.EndsWith("Count", StringComparison.Ordinal);
        var dispatch = combination.StartsWith("dispatch", StringComparison.Ordinal);
        var receipt = combination == "dispatchAndReceipt" || combination == "receiptAndCount";
        var goods = combination == "dispatchAndGoodsReceipt";

        Assert.Throws<ArgumentException>(() => new StockMovement(Guid.NewGuid(), count ? 5 : -5,
            count ? StockMovementType.Adjustment : StockMovementType.Removal, "Conflicting sources", OccurredAt,
            stockCountId: count ? Guid.NewGuid() : null, stockCountLineId: count ? Guid.NewGuid() : null,
            goodsReceiptId: goods ? Guid.NewGuid() : null, transferId: dispatch ? Guid.NewGuid() : null,
            transferReceiptId: receipt ? Guid.NewGuid() : null));
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_OmittedSourcesRemainUnknown(StockMovementType type, int quantity)
    {
        var movement = new StockMovement(Guid.NewGuid(), quantity, type, "Historical movement", OccurredAt);
        Assert.Null(movement.TransferId);
        Assert.Null(movement.TransferReceiptId);
    }

    [Theory]
    [InlineData(nameof(StockMovement.TransferId))]
    [InlineData(nameof(StockMovement.TransferReceiptId))]
    public void TransferSourceIdentifiers_HaveNoSetters(string name)
    {
        var property = typeof(StockMovement).GetProperty(name);
        Assert.NotNull(property);
        Assert.Null(property.SetMethod);
    }
}
