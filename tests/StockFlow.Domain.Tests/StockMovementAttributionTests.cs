using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Tests;

public sealed class StockMovementAttributionTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(5)]
    [InlineData(-3)]
    public void Constructor_WithAttributedAdjustment_PreservesCountAndLineIdentities(int change)
    {
        var inventoryId = Guid.NewGuid();
        var countId = Guid.NewGuid();
        var lineId = Guid.NewGuid();

        var movement = new StockMovement(inventoryId, change, StockMovementType.Adjustment,
            "Reviewed physical count", OccurredAt, countId, lineId);

        Assert.NotEqual(Guid.Empty, movement.Id);
        Assert.Equal(inventoryId, movement.InventoryId);
        Assert.Equal(countId, movement.StockCountId);
        Assert.Equal(lineId, movement.StockCountLineId);
        Assert.Equal(change, movement.QuantityChange);
        Assert.Equal(StockMovementType.Adjustment, movement.Type);
        Assert.Equal("Reviewed physical count", movement.Reason);
        Assert.Equal(OccurredAt, movement.OccurredAt);
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_WithoutAttribution_RemainsCompatibleWithExistingMovements(
        StockMovementType type, int change)
    {
        var movement = new StockMovement(Guid.NewGuid(), change, type,
            "Existing operation", OccurredAt);

        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
        Assert.Equal(type, movement.Type);
        Assert.Equal(change, movement.QuantityChange);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_WithOnlyOneAttributionIdentifier_Rejects(bool countOnly)
    {
        Assert.Throws<ArgumentException>(() => new StockMovement(
            Guid.NewGuid(), -3, StockMovementType.Adjustment, "Count discrepancy", OccurredAt,
            countOnly ? Guid.NewGuid() : null,
            countOnly ? null : Guid.NewGuid()));
    }

    [Theory]
    [InlineData(true, "stockCountId")]
    [InlineData(false, "stockCountLineId")]
    public void Constructor_WithEmptyAttributionIdentifier_Rejects(bool emptyCount, string parameter)
    {
        Assert.Throws<ArgumentException>(parameter, () => new StockMovement(
            Guid.NewGuid(), -3, StockMovementType.Adjustment, "Count discrepancy", OccurredAt,
            emptyCount ? Guid.Empty : Guid.NewGuid(),
            emptyCount ? Guid.NewGuid() : Guid.Empty));
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    public void Constructor_WithCountAttributionOnANonAdjustment_Rejects(StockMovementType type, int change)
    {
        Assert.Throws<ArgumentException>("type", () => new StockMovement(
            Guid.NewGuid(), change, type, "Not a count adjustment", OccurredAt,
            Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_WithAttribution_StillRejectsZeroChange()
    {
        Assert.Throws<ArgumentOutOfRangeException>("quantityChange", () => new StockMovement(
            Guid.NewGuid(), 0, StockMovementType.Adjustment, "No discrepancy", OccurredAt,
            Guid.NewGuid(), Guid.NewGuid()));
    }

    [Fact]
    public void Constructor_WithAttribution_StillRequiresAHumanReadableReason()
    {
        Assert.Throws<ArgumentException>("reason", () => new StockMovement(
            Guid.NewGuid(), -3, StockMovementType.Adjustment, " \t ", OccurredAt,
            Guid.NewGuid(), Guid.NewGuid()));
    }
}
