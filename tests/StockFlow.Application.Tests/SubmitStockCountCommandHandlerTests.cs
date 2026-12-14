using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.SubmitStockCount;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests;

public sealed class SubmitStockCountCommandHandlerTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task Submit_ValidatesEverySnapshotAndRecordsServerActorAndTime(int lineCount)
    {
        var f = new Fixture(lineCount: lineCount);
        using var cancellation = new CancellationTokenSource();

        await f.Handler.HandleAsync(f.Command, cancellation.Token);

        Assert.Equal(StockCountStatus.Submitted, f.Count.Status);
        Assert.Equal(f.Clock.UtcNow, f.Count.SubmittedAt);
        Assert.Equal(f.User.UserId, f.Count.SubmittedByUserId);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        Assert.Null(f.Count.ReviewedAt);
        Assert.Null(f.Count.AppliedAt);
        Assert.Same(f.Count, Assert.Single(f.Counts.SavedCounts));
        Assert.Equal(lineCount, f.Inventories.GetCallCount);
        Assert.Equal(1, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Equal(cancellation.Token, f.Counts.ReceivedToken);
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_WithZeroVariance_StillRequiresReview()
    {
        var f = new Fixture(counted: 100);

        await f.Handler.HandleAsync(f.Command);

        Assert.Equal(StockCountStatus.Submitted, f.Count.Status);
        Assert.All(f.Count.Lines, line => Assert.Equal(0, line.Variance));
        Assert.Null(f.Count.AppliedAt);
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_WithPhysicalCountBelowReservedStock_RecordsObservationWithoutApplyingIt()
    {
        var f = new Fixture(counted: 0);

        await f.Handler.HandleAsync(f.Command);

        Assert.Equal(StockCountStatus.Submitted, f.Count.Status);
        Assert.All(f.Count.Lines, line => Assert.Equal(-100, line.Variance));
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Submit_WithoutValidIdentity_DoesNotReadOrSave(bool nullUser)
    {
        var f = new Fixture();
        f.User.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.StockCountsManage)]
    [InlineData(StockFlowPolicies.StockCountsRead)]
    [InlineData(StockFlowPolicies.StockCountsReview)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    [InlineData(StockFlowPolicies.InventoryReceive)]
    public async Task Submit_WithoutSubmitCapability_DoesNotReadOrSave(string? permission)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (permission is not null) f.User.Permissions.Add(permission);

        await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Submit_WithoutAccess_RejectsBeforeRequestValidation(bool anonymous)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (anonymous) f.User.UserId = null;
        var command = new SubmitStockCountCommand(Guid.Empty, Guid.Empty);

        if (anonymous)
            await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(command));
        else
            await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(command));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true, "StockCountId")]
    [InlineData(false, "ExpectedVersion")]
    public async Task Submit_WithEmptyIdentifier_RejectsBeforeLookup(bool countId, string field)
    {
        var f = new Fixture();
        var command = countId
            ? f.Command with { StockCountId = Guid.Empty }
            : f.Command with { ExpectedVersion = Guid.Empty };

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => f.Handler.HandleAsync(command));

        Assert.Equal(field, error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Submit_WithMissingCount_RejectsWithoutReadingInventory()
    {
        var f = new Fixture(includeCount: false);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("Stock count", error.ResourceName);
        Assert.Equal(f.Count.Id, error.ResourceId);
        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Submit_WithStaleCountVersion_RejectsBeforeSnapshotValidation()
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { ExpectedVersion = Guid.NewGuid() }));

        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Submit_WhenNotDraft_RejectsBeforeSnapshotValidation(StockCountStatus status)
    {
        var f = new Fixture(status: status);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Submit_WithEmptyCount_RejectsWithoutReadingInventory()
    {
        var f = new Fixture(lineCount: 0);

        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Submit_WithMissingInventoryOnAnyLine_DoesNotPartiallySubmit(int position)
    {
        var f = new Fixture(issue: "missing", affectedPosition: position);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("Inventory", error.ResourceName);
        Assert.Equal(f.Rows[position].Id, error.ResourceId);
        Assert.Equal(position + 1, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Submit_WithStaleVersionOnAnyLine_RejectsEvenWhenOnHandStillMatches(int position)
    {
        var f = new Fixture(issue: "version", affectedPosition: position);

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(position + 1, f.Inventories.GetCallCount);
        Assert.Equal(f.Rows[position].QuantityOnHand, f.OriginalLines[position].CapturedQuantityOnHand);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Submit_WithMatchingTokenButDifferentCapturedQuantity_RejectsInconsistentSnapshot()
    {
        var f = new Fixture(issue: "quantity", affectedPosition: 2);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(3, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("warehouse")]
    [InlineData("product")]
    public async Task Submit_WithInventoryIdentityMismatch_PreservesSession(string issue)
    {
        var f = new Fixture(issue: issue, affectedPosition: 2);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(" 123")]
    [InlineData("123 ")]
    [InlineData("0123")]
    public async Task Submit_WithNonidenticalOpaqueToken_DoesNotNormalizeHistoricalSnapshot(string capturedVersion)
    {
        var f = new Fixture(issue: "tokenText", capturedToken: capturedVersion);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(capturedVersion, f.OriginalLines[0].CapturedInventoryVersion);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Submit_WhenAlreadyCancelled_DoesNotReadOrSave()
    {
        var f = new Fixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            f.Handler.HandleAsync(f.Command, cancellation.Token));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData("default")]
    [InlineData("nonUtc")]
    [InlineData("beforeCreation")]
    [InlineData("beforeLatestObservation")]
    public async Task Submit_WithInvalidServerClock_PreservesDraft(string scenario)
    {
        var f = new Fixture();
        f.Clock.UtcNow = scenario switch
        {
            "default" => default,
            "nonUtc" => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(2)),
            "beforeCreation" => f.Count.CreatedAt.AddTicks(-1),
            _ => f.OriginalLines.Last().CountedAt.AddTicks(-1)
        };

        await Assert.ThrowsAnyAsync<ArgumentException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("conflict")]
    [InlineData("unexpected")]
    [InlineData("cancelled")]
    public async Task Submit_WhenSaveFails_PropagatesWithoutRetryOrSeparateInventorySave(string scenario)
    {
        var f = new Fixture();
        Exception failure = scenario switch
        {
            "conflict" => new StockCountConflictException(f.Count.Id, "Simulated concurrent submission"),
            "cancelled" => new OperationCanceledException("Simulated cancellation"),
            _ => new InvalidOperationException("Simulated save failure")
        };
        f.Counts.SaveException = failure;

        Assert.Same(failure, await Record.ExceptionAsync(() => f.Handler.HandleAsync(f.Command)));

        Assert.Equal(1, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Empty(f.Counts.SavedCounts);
        // The fake does not roll back mutated objects. Discard this operation's scope.
        Assert.Equal(StockCountStatus.Submitted, f.Count.Status);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_WhenRepeated_RejectsWithoutAnotherSaveOrInventoryLookup()
    {
        var f = new Fixture();
        await f.Handler.HandleAsync(f.Command);
        var submittedAt = f.Count.SubmittedAt;
        var submittedBy = f.Count.SubmittedByUserId;

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(1, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(f.Rows.Count, f.Inventories.GetCallCount);
        Assert.Equal(submittedAt, f.Count.SubmittedAt);
        Assert.Equal(submittedBy, f.Count.SubmittedByUserId);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_AfterExplicitDraftRecount_UsesTheNewObservationAndFreshCountVersion()
    {
        var f = new Fixture(issue: "version", affectedPosition: 2);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        var stale = f.OriginalLines[2];
        var row = f.Rows[2];
        f.Count.RemoveLine(stale.Id);
        f.Count.AddLine(row.Id, row.ProductId, stale.ProductSku, stale.ProductName,
            row.QuantityOnHand, 98, "changed-version", f.Clock.UtcNow,
            f.User.UserId!.Value, "Explicit physical recount.");
        await f.Counts.SaveDraftAsync(f.Count);
        var reloaded = await f.Counts.GetByIdAsync(f.Count.Id);
        Assert.NotNull(reloaded);

        await f.Handler.HandleAsync(f.Command with { ExpectedVersion = reloaded.Value.Version });

        Assert.Equal(StockCountStatus.Submitted, f.Count.Status);
        Assert.Equal(1, f.Counts.SubmissionSaveCallCount);
        Assert.NotEqual(stale.Id, f.Count.Lines.Last().Id);
        Assert.Equal("changed-version", f.Count.Lines.Last().CapturedInventoryVersion);
        Assert.Equal(98, f.Count.Lines.Last().CountedQuantity);
        Assert.Equal(97, stale.CountedQuantity);
        f.AssertInventoryUnchanged();
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeStockCountRepository Counts { get; } = new();
        public FakeInventoryRepository Inventories { get; } = new();
        public FakeClock Clock { get; } = new()
        {
            UtcNow = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero)
        };
        public StockCount Count { get; }
        public List<InventoryEntity> Rows { get; } = new();
        public StockCountLine[] OriginalLines { get; }
        public SubmitStockCountCommand Command { get; }
        public SubmitStockCountCommandHandler Handler { get; }
        private readonly StockCountStatus _initialStatus;
        private readonly List<StockMovement[]> _movements = new();

        public Fixture(int lineCount = 3, int counted = 97, bool includeCount = true,
            StockCountStatus status = StockCountStatus.Draft, string? issue = null,
            int affectedPosition = 0, string capturedToken = "123")
        {
            _initialStatus = status;
            User.Permissions.Add(StockFlowPolicies.StockCountsSubmit);
            Count = new StockCount(Guid.NewGuid(), "DEMO-BRU", "Brussels Warehouse", "Cycle count",
                Clock.UtcNow.AddMinutes(-30), Guid.NewGuid());
            for (var i = 0; i < lineCount; i++)
            {
                var affected = i == affectedPosition;
                var inventory = new InventoryEntity(Guid.NewGuid(),
                    affected && issue == "warehouse" ? Guid.NewGuid() : Count.WarehouseId);
                inventory.ReceiveStock(100, "Existing receipt", Clock.UtcNow.AddHours(-1));
                inventory.ReserveStock(30);
                Rows.Add(inventory);
                _movements.Add(inventory.PendingMovements.ToArray());
                if (!(affected && issue == "missing"))
                    Inventories.Add(inventory, affected && issue == "version" ? "changed-version" : "123");
                Count.AddLine(inventory.Id,
                    affected && issue == "product" ? Guid.NewGuid() : inventory.ProductId,
                    $"DEMO-{i}", $"Synthetic product {i}",
                    affected && issue == "quantity" ? 99 : 100, counted,
                    affected && issue == "tokenText" ? capturedToken : "123",
                    Clock.UtcNow.AddMinutes(-20 + i * 5), Guid.NewGuid(), "Shelf checked.");
            }
            OriginalLines = Count.Lines.ToArray();
            if (status != StockCountStatus.Draft)
            {
                Count.Submit(Clock.UtcNow.AddMinutes(-5), Guid.NewGuid());
                if (status == StockCountStatus.Rejected)
                    Count.Reject(Clock.UtcNow.AddMinutes(-3), Guid.NewGuid(), "Recount required.");
                else if (status is StockCountStatus.Approved or StockCountStatus.Applied)
                    Count.Approve(Clock.UtcNow.AddMinutes(-3), Guid.NewGuid(), "Reviewed.");
                if (status == StockCountStatus.Applied)
                    Count.MarkApplied(Clock.UtcNow.AddMinutes(-1), Guid.NewGuid());
            }
            var version = Guid.NewGuid();
            if (includeCount) Counts.AddTracked(Count, version);
            Command = new SubmitStockCountCommand(Count.Id, version);
            Handler = new SubmitStockCountCommandHandler(User, Counts, Inventories, Clock);
        }

        public void AssertInventoryUnchanged()
        {
            for (var i = 0; i < Rows.Count; i++)
            {
                Assert.Equal(100, Rows[i].QuantityOnHand);
                Assert.Equal(30, Rows[i].QuantityReserved);
                Assert.Equal(70, Rows[i].QuantityAvailable);
                Assert.Equal(_movements[i], Rows[i].PendingMovements.ToArray());
            }
            Assert.Equal(0, Inventories.SaveCallCount);
        }

        public void AssertUnchanged()
        {
            Assert.Equal(_initialStatus, Count.Status);
            Assert.Equal(OriginalLines, Count.Lines.ToArray());
            if (_initialStatus == StockCountStatus.Draft)
            {
                Assert.Null(Count.SubmittedAt);
                Assert.Null(Count.SubmittedByUserId);
            }
            Assert.Equal(0, Counts.SubmissionSaveCallCount);
            Assert.Equal(0, Counts.SaveCallCount);
            Assert.Empty(Counts.SavedCounts);
            AssertInventoryUnchanged();
        }

        public void AssertNoReadsOrWrites()
        {
            Assert.Equal(0, Counts.GetCallCount);
            Assert.Equal(0, Inventories.GetCallCount);
            AssertUnchanged();
        }
    }
}
