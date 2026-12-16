using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Tests;

public sealed class StockMovementActorTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_PreservesExplicitActor(StockMovementType type, int quantity)
    {
        var actorId = Guid.NewGuid();
        var movement = new StockMovement(Guid.NewGuid(), quantity, type,
            "Recorded operation", OccurredAt, actorUserId: actorId);

        Assert.Equal(actorId, movement.ActorUserId);
        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
        Assert.Equal(quantity, movement.QuantityChange);
        Assert.Equal(type, movement.Type);
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_OmittedOrNullActorRemainsUnknown(StockMovementType type, int quantity)
    {
        var omitted = new StockMovement(Guid.NewGuid(), quantity, type, "Historical movement", OccurredAt);
        var explicitNull = new StockMovement(Guid.NewGuid(), quantity, type,
            "Historical movement", OccurredAt, actorUserId: null);

        Assert.Null(omitted.ActorUserId);
        Assert.Null(explicitNull.ActorUserId);
    }

    [Theory]
    [InlineData(StockMovementType.Receipt, 5)]
    [InlineData(StockMovementType.Removal, -5)]
    [InlineData(StockMovementType.Adjustment, 5)]
    [InlineData(StockMovementType.Adjustment, -5)]
    public void Constructor_RejectsEmptyActor(StockMovementType type, int quantity)
    {
        Assert.Throws<ArgumentException>("actorUserId", () => new StockMovement(
            Guid.NewGuid(), quantity, type, "Recorded operation", OccurredAt, actorUserId: Guid.Empty));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(-5)]
    public void Constructor_PreservesActorAlongsideCountAttribution(int quantity)
    {
        var actorId = Guid.NewGuid();
        var countId = Guid.NewGuid();
        var lineId = Guid.NewGuid();
        var movement = new StockMovement(Guid.NewGuid(), quantity, StockMovementType.Adjustment,
            "Approved physical count", OccurredAt, countId, lineId, actorId);

        Assert.Equal(actorId, movement.ActorUserId);
        Assert.Equal(countId, movement.StockCountId);
        Assert.Equal(lineId, movement.StockCountLineId);
    }

    [Fact]
    public void ActorIdentifier_HasNoSetter()
    {
        var property = typeof(StockMovement).GetProperty(nameof(StockMovement.ActorUserId));
        Assert.NotNull(property);
        Assert.Null(property.SetMethod);
    }
}
