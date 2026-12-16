using StockFlow.Application.Inventory.Reconciliation;

namespace StockFlow.Application.Tests;

public sealed class InventoryReconciliationDtoTests
{
    [Theory]
    [InlineData(0, 0, 0L)]
    [InlineData(20, 0, 20L)]
    [InlineData(20, 6, 14L)]
    [InlineData(20, 20, 0L)]
    [InlineData(int.MaxValue, int.MaxValue - 1, 1L)]
    public void Available_UsesOnHandMinusReservedWithoutSubtractingMovementsAgain(int onHand, int reserved, long expected)
    {
        var result = Create(onHand, reserved, reserved, movementCount: 3, movementChange: -50);

        Assert.Equal(expected, result.QuantityAvailable);
    }

    [Theory]
    [InlineData(0, 0L, 0L, ReconciliationStatus.Match)]
    [InlineData(10, 10L, 0L, ReconciliationStatus.Match)]
    [InlineData(10, 8L, 2L, ReconciliationStatus.Mismatch)]
    [InlineData(8, 10L, -2L, ReconciliationStatus.Mismatch)]
    [InlineData(int.MaxValue, 2147483649L, -2L, ReconciliationStatus.Mismatch)]
    [InlineData(0, 4000000000L, -4000000000L, ReconciliationStatus.Mismatch)]
    public void Reservations_ReportSignedDifferenceAndStatusUsingLongArithmetic(
        int reserved, long activeQuantity, long difference, ReconciliationStatus status)
    {
        var result = Create(int.MaxValue, reserved, activeQuantity);

        Assert.Equal(difference, result.ReservationDifference);
        Assert.Equal(status, result.ReservationStatus);
    }

    [Theory]
    [InlineData(0, 0L, 0L)]
    [InlineData(100, 1L, 100L)]
    [InlineData(100, 3L, 100L)]
    [InlineData(100, 4L, 0L)]
    [InlineData(10, 5L, -10L)]
    [InlineData(int.MaxValue, 4000000000L, 5000000000L)]
    public void MovementHistory_AlwaysReportsInsufficientEvidenceWithoutTrustedOpeningAndCompleteness(
        int onHand, long movementCount, long movementChange)
    {
        var result = Create(onHand, 0, 0, movementCount, movementChange);

        Assert.Equal(ReconciliationStatus.InsufficientEvidence, result.MovementHistoryStatus);
        Assert.Equal(movementCount, result.RecordedMovementCount);
        Assert.Equal(movementChange, result.RecordedMovementQuantityChange);
    }

    [Fact]
    public void MatchingMovementTotal_DoesNotConcealReservationMismatch()
    {
        var result = Create(onHand: 100, reserved: 10, activeQuantity: 8, movementCount: 4, movementChange: 100);

        Assert.Equal(ReconciliationStatus.Mismatch, result.ReservationStatus);
        Assert.Equal(ReconciliationStatus.InsufficientEvidence, result.MovementHistoryStatus);
        Assert.Equal(90L, result.QuantityAvailable);
    }

    [Fact]
    public void MatchingReservations_DoNotConfirmPhysicalStockOrCompleteMovementHistory()
    {
        var result = Create(onHand: 100, reserved: 10, activeQuantity: 10, movementCount: 0, movementChange: 0);

        Assert.Equal(ReconciliationStatus.Match, result.ReservationStatus);
        Assert.Equal(ReconciliationStatus.InsufficientEvidence, result.MovementHistoryStatus);
        Assert.Equal(0L, result.ReservationDifference);
    }

    [Fact]
    public void NoMovementHistory_IsDistinguishableFromRecordedChangesThatNetToZero()
    {
        var empty = Create(0, 0, 0);
        var netZero = empty with { RecordedMovementCount = 2, RecordedMovementQuantityChange = 0 };

        Assert.Equal(empty.RecordedMovementQuantityChange, netZero.RecordedMovementQuantityChange);
        Assert.NotEqual(empty.RecordedMovementCount, netZero.RecordedMovementCount);
        Assert.Equal(ReconciliationStatus.InsufficientEvidence, empty.MovementHistoryStatus);
        Assert.Equal(ReconciliationStatus.InsufficientEvidence, netZero.MovementHistoryStatus);
    }

    private static InventoryReconciliationDto Create(int onHand, int reserved, long activeQuantity,
        long movementCount = 0, long movementChange = 0) => new(
            Guid.NewGuid(), Guid.NewGuid(), "Chair", "CHAIR", Guid.NewGuid(), "Brussels", "BRU",
            onHand, reserved, activeQuantity, movementCount, movementChange);
}
