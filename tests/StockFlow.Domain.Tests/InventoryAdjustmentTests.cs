using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Domain.Tests;

public sealed class InventoryAdjustmentTests
{
    private static readonly DateTimeOffset OccurredAt =
        new(2026, 11, 27, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(100, 30, 5, 105)]
    [InlineData(100, 30, -3, 97)]
    [InlineData(100, 30, -70, 30)]
    [InlineData(100, 0, -100, 0)]
    [InlineData(0, 0, int.MaxValue, int.MaxValue)]
    [InlineData(int.MaxValue, 0, -int.MaxValue, 0)]
    [InlineData(100, 100, 5, 105)]
    [InlineData(0, 0, 1, 1)]
    public void AdjustStock_WithValidChange_UpdatesPhysicalStockAndCreatesOneAdjustment(
        int onHand, int reserved, int change, int expectedOnHand)
    {
        var inventory = CreateInventory(onHand, reserved);
        var originalMovements = inventory.PendingMovements.ToArray();
        var originalId = inventory.Id;
        var productId = inventory.ProductId;
        var warehouseId = inventory.WarehouseId;

        inventory.AdjustStock(change, "Physical count discrepancy", OccurredAt);

        Assert.Equal(originalId, inventory.Id);
        Assert.Equal(productId, inventory.ProductId);
        Assert.Equal(warehouseId, inventory.WarehouseId);
        Assert.Equal(expectedOnHand, inventory.QuantityOnHand);
        Assert.Equal(reserved, inventory.QuantityReserved);
        Assert.Equal(expectedOnHand - reserved, inventory.QuantityAvailable);
        Assert.Equal(originalMovements.Length + 1, inventory.PendingMovements.Count);
        Assert.Equal(originalMovements, inventory.PendingMovements.Take(originalMovements.Length).ToArray());
        var movement = inventory.PendingMovements.Last();
        Assert.NotEqual(Guid.Empty, movement.Id);
        Assert.Equal(inventory.Id, movement.InventoryId);
        Assert.Equal(change, movement.QuantityChange);
        Assert.Equal(StockMovementType.Adjustment, movement.Type);
        Assert.Equal("Physical count discrepancy", movement.Reason);
        Assert.Equal(OccurredAt, movement.OccurredAt);
        Assert.Null(movement.StockCountId);
        Assert.Null(movement.StockCountLineId);
    }

    [Fact]
    public void AdjustStock_WithZeroChange_PreservesBalancesAndPendingHistory()
    {
        var inventory = CreateInventory();
        var movements = inventory.PendingMovements.ToArray();

        Assert.Throws<ArgumentOutOfRangeException>("quantityChange", () =>
            inventory.AdjustStock(0, "No discrepancy", OccurredAt));

        AssertUnchanged(inventory, 100, 30, movements);
    }

    [Theory]
    [InlineData(100, 30, -71)]
    [InlineData(100, 0, -101)]
    [InlineData(0, 0, -1)]
    [InlineData(100, 0, int.MinValue)]
    public void AdjustStock_WithNegativeResultOrReservationConflict_PreservesState(
        int onHand, int reserved, int change)
    {
        var inventory = CreateInventory(onHand, reserved);
        var movements = inventory.PendingMovements.ToArray();

        Assert.Throws<InvalidOperationException>(() =>
            inventory.AdjustStock(change, "Count discrepancy", OccurredAt));

        AssertUnchanged(inventory, onHand, reserved, movements);
    }

    [Theory]
    [InlineData(int.MaxValue, 1)]
    [InlineData(1, int.MaxValue)]
    public void AdjustStock_WhenAdditionOverflows_PreservesState(int onHand, int change)
    {
        var inventory = CreateInventory(onHand, 0);
        var movements = inventory.PendingMovements.ToArray();

        Assert.Throws<OverflowException>(() =>
            inventory.AdjustStock(change, "Count discrepancy", OccurredAt));

        AssertUnchanged(inventory, onHand, 0, movements);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public void AdjustStock_WithMissingReason_PreservesState(string? reason)
    {
        var inventory = CreateInventory();
        var movements = inventory.PendingMovements.ToArray();

        Assert.Throws<ArgumentException>("reason", () =>
            inventory.AdjustStock(-3, reason!, OccurredAt));

        AssertUnchanged(inventory, 100, 30, movements);
    }

    [Theory]
    [InlineData("default")]
    [InlineData("positiveOffset")]
    [InlineData("negativeOffset")]
    public void AdjustStock_WithInvalidTimestamp_PreservesState(string scenario)
    {
        var inventory = CreateInventory();
        var movements = inventory.PendingMovements.ToArray();
        var timestamp = scenario switch
        {
            "default" => default,
            "positiveOffset" => OccurredAt.ToOffset(TimeSpan.FromHours(2)),
            _ => OccurredAt.ToOffset(TimeSpan.FromHours(-3))
        };

        Assert.Throws<ArgumentException>("occurredAt", () =>
            inventory.AdjustStock(5, "Count discrepancy", timestamp));

        AssertUnchanged(inventory, 100, 30, movements);
    }

    [Fact]
    public void AdjustStock_WithSuccessiveChanges_RecordsDistinctMovementsForEachChange()
    {
        var inventory = CreateInventory();
        var original = inventory.PendingMovements.ToArray();

        inventory.AdjustStock(5, "First count", OccurredAt);
        inventory.AdjustStock(-10, "Later count", OccurredAt.AddMinutes(5));

        Assert.Equal(95, inventory.QuantityOnHand);
        Assert.Equal(30, inventory.QuantityReserved);
        Assert.Equal(65, inventory.QuantityAvailable);
        var adjustments = inventory.PendingMovements.Skip(original.Length).ToArray();
        Assert.Equal(original.Length + 2, inventory.PendingMovements.Count);
        Assert.Equal(new[] { 5, -10 }, adjustments.Select(item => item.QuantityChange).ToArray());
        Assert.NotEqual(adjustments[0].Id, adjustments[1].Id);
        Assert.All(adjustments, item => Assert.Equal(StockMovementType.Adjustment, item.Type));
        Assert.Equal(original, inventory.PendingMovements.Take(original.Length).ToArray());
    }

    [Fact]
    public void AdjustStock_AfterRejectedChange_AllowsAValidAdjustmentWithoutAnExtraMovement()
    {
        var inventory = CreateInventory();
        var movements = inventory.PendingMovements.ToArray();
        Assert.Throws<InvalidOperationException>(() =>
            inventory.AdjustStock(-71, "Invalid discrepancy", OccurredAt));
        AssertUnchanged(inventory, 100, 30, movements);

        inventory.AdjustStock(-3, "Verified discrepancy", OccurredAt);

        Assert.Equal(97, inventory.QuantityOnHand);
        Assert.Equal(30, inventory.QuantityReserved);
        Assert.Equal(67, inventory.QuantityAvailable);
        Assert.Equal(movements.Length + 1, inventory.PendingMovements.Count);
        Assert.Equal(-3, inventory.PendingMovements.Last().QuantityChange);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(-3)]
    public void AdjustStock_WithAttribution_LinksTheSingleNewMovementToTheCountAndLine(int change)
    {
        var inventory = CreateInventory();
        var original = inventory.PendingMovements.ToArray();
        var countId = Guid.NewGuid();
        var lineId = Guid.NewGuid();

        inventory.AdjustStock(change, "Reviewed physical count", OccurredAt, countId, lineId);

        Assert.Equal(100 + change, inventory.QuantityOnHand);
        Assert.Equal(30, inventory.QuantityReserved);
        Assert.Equal(70 + change, inventory.QuantityAvailable);
        Assert.Equal(original.Length + 1, inventory.PendingMovements.Count);
        Assert.Equal(original, inventory.PendingMovements.Take(original.Length).ToArray());
        var movement = inventory.PendingMovements.Last();
        Assert.Equal(countId, movement.StockCountId);
        Assert.Equal(lineId, movement.StockCountLineId);
        Assert.Equal(inventory.Id, movement.InventoryId);
        Assert.Equal(change, movement.QuantityChange);
        Assert.Equal(StockMovementType.Adjustment, movement.Type);
        Assert.Equal(OccurredAt, movement.OccurredAt);
        Assert.All(original, item =>
        {
            Assert.Null(item.StockCountId);
            Assert.Null(item.StockCountLineId);
        });
    }

    [Theory]
    [InlineData("countOnly")]
    [InlineData("lineOnly")]
    [InlineData("emptyCount")]
    [InlineData("emptyLine")]
    [InlineData("bothEmpty")]
    public void AdjustStock_WithInvalidAttribution_PreservesBalancesAndPendingHistory(string scenario)
    {
        var inventory = CreateInventory();
        var original = inventory.PendingMovements.ToArray();
        Guid? countId = scenario switch
        {
            "lineOnly" => null,
            "emptyCount" or "bothEmpty" => Guid.Empty,
            _ => Guid.NewGuid()
        };
        Guid? lineId = scenario switch
        {
            "countOnly" => null,
            "emptyLine" or "bothEmpty" => Guid.Empty,
            _ => Guid.NewGuid()
        };

        Assert.Throws<ArgumentException>(() => inventory.AdjustStock(
            -3, "Reviewed physical count", OccurredAt, countId, lineId));

        AssertUnchanged(inventory, 100, 30, original);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AdjustStock_WithAttribution_StillProtectsReservationsAndIntegerBounds(bool overflow)
    {
        var onHand = overflow ? int.MaxValue : 100;
        var inventory = CreateInventory(onHand, 30);
        var original = inventory.PendingMovements.ToArray();
        Action adjust = () => inventory.AdjustStock(
            overflow ? 1 : -71, "Reviewed physical count", OccurredAt,
            Guid.NewGuid(), Guid.NewGuid());

        if (overflow) Assert.Throws<OverflowException>(adjust);
        else Assert.Throws<InvalidOperationException>(adjust);

        AssertUnchanged(inventory, onHand, 30, original);
    }

    [Fact]
    public void AdjustStock_WithAttribution_RejectsZeroVarianceWithoutCreatingAMovement()
    {
        var inventory = CreateInventory();
        var original = inventory.PendingMovements.ToArray();

        Assert.Throws<ArgumentOutOfRangeException>("quantityChange", () => inventory.AdjustStock(
            0, "No discrepancy", OccurredAt, Guid.NewGuid(), Guid.NewGuid()));

        AssertUnchanged(inventory, 100, 30, original);
    }

    [Fact]
    public void AdjustStock_ForSeparateObservations_PreservesEachMovementsAttribution()
    {
        var inventory = CreateInventory();
        var originalCount = inventory.PendingMovements.Count;
        var firstCountId = Guid.NewGuid();
        var firstLineId = Guid.NewGuid();
        var secondCountId = Guid.NewGuid();
        var secondLineId = Guid.NewGuid();

        inventory.AdjustStock(-3, "First observation", OccurredAt, firstCountId, firstLineId);
        inventory.AdjustStock(5, "Later observation", OccurredAt.AddHours(1), secondCountId, secondLineId);

        var adjustments = inventory.PendingMovements.Skip(originalCount).ToArray();
        Assert.Equal(2, adjustments.Length);
        Assert.Equal(firstCountId, adjustments[0].StockCountId);
        Assert.Equal(firstLineId, adjustments[0].StockCountLineId);
        Assert.Equal(secondCountId, adjustments[1].StockCountId);
        Assert.Equal(secondLineId, adjustments[1].StockCountLineId);
        Assert.NotEqual(adjustments[0].Id, adjustments[1].Id);
    }

    [Fact]
    public void AdjustStock_AfterInvalidAttribution_CanCreateOneValidAttributedMovement()
    {
        var inventory = CreateInventory();
        var original = inventory.PendingMovements.ToArray();
        var countId = Guid.NewGuid();
        var lineId = Guid.NewGuid();
        Assert.Throws<ArgumentException>(() => inventory.AdjustStock(
            -3, "Missing line reference", OccurredAt, countId));
        AssertUnchanged(inventory, 100, 30, original);

        inventory.AdjustStock(-3, "Reviewed physical count", OccurredAt, countId, lineId);

        Assert.Equal(original.Length + 1, inventory.PendingMovements.Count);
        Assert.Equal(97, inventory.QuantityOnHand);
        Assert.Equal(countId, inventory.PendingMovements.Last().StockCountId);
        Assert.Equal(lineId, inventory.PendingMovements.Last().StockCountLineId);
    }

    private static Inventory CreateInventory(int onHand = 100, int reserved = 30)
    {
        var inventory = new Inventory(Guid.NewGuid(), Guid.NewGuid());
        if (onHand > 0)
            inventory.ReceiveStock(onHand, "Existing receipt", OccurredAt.AddHours(-1));
        if (reserved > 0)
            inventory.ReserveStock(reserved);
        return inventory;
    }

    private static void AssertUnchanged(
        Inventory inventory, int onHand, int reserved, StockMovement[] movements)
    {
        Assert.Equal(onHand, inventory.QuantityOnHand);
        Assert.Equal(reserved, inventory.QuantityReserved);
        Assert.Equal(onHand - reserved, inventory.QuantityAvailable);
        Assert.Equal(movements, inventory.PendingMovements.ToArray());
    }
}
