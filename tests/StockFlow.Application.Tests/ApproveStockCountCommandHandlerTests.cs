using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.ApproveStockCount;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests;

public sealed class ApproveStockCountCommandHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(97)]
    [InlineData(100)]
    public async Task Approve_RecordsIndependentReviewWithoutApplyingAdjustments(int counted)
    {
        var f = new Fixture(counted: counted);
        using var cancellation = new CancellationTokenSource();

        await f.Handler.HandleAsync(f.Command with { Reason = "  Independent review completed.  " }, cancellation.Token);

        Assert.Equal(StockCountStatus.Approved, f.Count.Status);
        Assert.Equal(f.Clock.UtcNow, f.Count.ReviewedAt);
        Assert.Equal(f.User.UserId, f.Count.ReviewedByUserId);
        Assert.Equal("Independent review completed.", f.Count.ReviewReason);
        Assert.Null(f.Count.AppliedAt);
        Assert.Null(f.Count.AppliedByUserId);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        Assert.Equal(f.SubmittedAt, f.Count.SubmittedAt);
        Assert.Equal(f.SubmitterId, f.Count.SubmittedByUserId);
        Assert.Same(f.Count, Assert.Single(f.Counts.SavedCounts));
        Assert.Equal(1, f.Counts.ReviewSaveCallCount);
        Assert.Equal(0, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Equal(cancellation.Token, f.Counts.ReceivedToken);
        Assert.Equal(3, f.Inventories.GetCallCount);
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Approve_AtSubmissionTimestamp_IsAllowed()
    {
        var f = new Fixture();
        f.Clock.UtcNow = f.SubmittedAt;

        await f.Handler.HandleAsync(f.Command);

        Assert.Equal(StockCountStatus.Approved, f.Count.Status);
        Assert.Equal(f.SubmittedAt, f.Count.ReviewedAt);
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Approve_ByCreatorWhoNeitherCountedNorSubmitted_IsAllowed()
    {
        var f = new Fixture();
        f.User.UserId = f.Count.CreatedByUserId;

        await f.Handler.HandleAsync(f.Command);

        Assert.Equal(StockCountStatus.Approved, f.Count.Status);
        Assert.Equal(f.Count.CreatedByUserId, f.Count.ReviewedByUserId);
    }

    [Fact]
    public async Task Approve_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Approve_WithoutValidIdentity_DoesNotReadOrSave(bool nullUser)
    {
        var f = new Fixture();
        f.User.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.StockCountsRead)]
    [InlineData(StockFlowPolicies.StockCountsManage)]
    [InlineData(StockFlowPolicies.StockCountsSubmit)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    [InlineData(StockFlowPolicies.InventoryReceive)]
    public async Task Approve_WithoutReviewCapability_DoesNotReadOrSave(string? permission)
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
    public async Task Approve_WithEmptyIdentifier_RejectsBeforeLookup(bool countId)
    {
        var f = new Fixture();
        var command = countId
            ? f.Command with { StockCountId = Guid.Empty }
            : f.Command with { ExpectedVersion = Guid.Empty };

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => f.Handler.HandleAsync(command));

        Assert.Equal(countId ? "StockCountId" : "ExpectedVersion", error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public async Task Approve_WithMissingReason_RejectsBeforeLookup(string? reason)
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            f.Handler.HandleAsync(f.Command with { Reason = reason! }));

        Assert.Equal("Reason", error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Approve_WithoutAccess_RejectsBeforeRequestValidation(bool anonymous)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (anonymous) f.User.UserId = null;
        var command = new ApproveStockCountCommand(Guid.Empty, Guid.Empty, "");

        if (anonymous)
            await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(command));
        else
            await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(command));

        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Approve_WithMissingCount_DoesNotReadInventoryOrSave()
    {
        var f = new Fixture(includeCount: false);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("Stock count", error.ResourceName);
        Assert.Equal(f.Count.Id, error.ResourceId);
        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Approve_WithStaleCountVersion_RejectsBeforeInventoryLookup()
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { ExpectedVersion = Guid.NewGuid() }));

        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Approve_WhenNotSubmitted_PreservesOriginalState(StockCountStatus status)
    {
        var f = new Fixture(status: status);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Approve_BySubmitterOrAnyCounter_IsForbiddenBeforeSnapshotLookup(int counterPosition)
    {
        var f = new Fixture();
        f.User.UserId = counterPosition < 0
            ? f.SubmitterId
            : f.OriginalLines[counterPosition].CountedByUserId;

        await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Approve_WithMissingInventoryOnAnyLine_DoesNotPartiallyApprove(int position)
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
    public async Task Approve_WithStaleInventoryOnAnyLine_RejectsEvenWhenQuantityMatches(int position)
    {
        var f = new Fixture(issue: "version", affectedPosition: position);

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(f.Rows[position].QuantityOnHand, f.OriginalLines[position].CapturedQuantityOnHand);
        Assert.Equal(position + 1, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Approve_WithMatchingTokenButDifferentSnapshotQuantity_Rejects()
    {
        var f = new Fixture(issue: "quantity", affectedPosition: 2);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("warehouse")]
    [InlineData("product")]
    public async Task Approve_WithInventoryIdentityMismatch_PreservesSession(string issue)
    {
        var f = new Fixture(issue: issue, affectedPosition: 2);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(" 123")]
    [InlineData("123 ")]
    [InlineData("0123")]
    public async Task Approve_WithNonidenticalToken_DoesNotNormalizeHistoricalSnapshot(string token)
    {
        var f = new Fixture(issue: "tokenText", capturedToken: token);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(token, f.OriginalLines[0].CapturedInventoryVersion);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("default")]
    [InlineData("nonUtc")]
    [InlineData("beforeSubmission")]
    public async Task Approve_WithInvalidServerClock_PreservesSubmittedSession(string scenario)
    {
        var f = new Fixture();
        f.Clock.UtcNow = scenario switch
        {
            "default" => default,
            "nonUtc" => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(2)),
            _ => f.SubmittedAt.AddTicks(-1)
        };

        await Assert.ThrowsAnyAsync<ArgumentException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Fact]
    public async Task Approve_WhenAlreadyCancelled_DoesNotReadOrSave()
    {
        var f = new Fixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            f.Handler.HandleAsync(f.Command, cancellation.Token));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData("conflict")]
    [InlineData("unexpected")]
    [InlineData("cancelled")]
    public async Task Approve_WhenSaveFails_PropagatesWithoutRetryOrInventorySave(string scenario)
    {
        var f = new Fixture();
        Exception failure = scenario switch
        {
            "conflict" => new StockCountConflictException(f.Count.Id, "Simulated concurrent review"),
            "cancelled" => new OperationCanceledException("Simulated cancellation"),
            _ => new InvalidOperationException("Simulated save failure")
        };
        f.Counts.SaveException = failure;

        Assert.Same(failure, await Record.ExceptionAsync(() => f.Handler.HandleAsync(f.Command)));

        Assert.Equal(1, f.Counts.ReviewSaveCallCount);
        Assert.Equal(0, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Empty(f.Counts.SavedCounts);
        // The fake does not roll back mutated objects. Discard the failed operation's scope.
        Assert.Equal(StockCountStatus.Approved, f.Count.Status);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Approve_WhenRepeated_DoesNotOverwriteReviewOrRecheckInventory()
    {
        var f = new Fixture();
        await f.Handler.HandleAsync(f.Command);
        var reviewedAt = f.Count.ReviewedAt;
        var reviewer = f.Count.ReviewedByUserId;
        var reason = f.Count.ReviewReason;

        await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { Reason = "Replacement review" }));

        Assert.Equal(1, f.Counts.ReviewSaveCallCount);
        Assert.Equal(3, f.Inventories.GetCallCount);
        Assert.Equal(reviewedAt, f.Count.ReviewedAt);
        Assert.Equal(reviewer, f.Count.ReviewedByUserId);
        Assert.Equal(reason, f.Count.ReviewReason);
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
        public Guid SubmitterId { get; } = Guid.NewGuid();
        public DateTimeOffset SubmittedAt { get; }
        public List<InventoryEntity> Rows { get; } = new();
        public StockCountLine[] OriginalLines { get; }
        public ApproveStockCountCommand Command { get; }
        public ApproveStockCountCommandHandler Handler { get; }
        private readonly StockCountStatus _initialStatus;
        private readonly List<StockMovement[]> _movements = new();
        private readonly (DateTimeOffset? At, Guid? By, string? Reason) _review;

        public Fixture(int counted = 97, bool includeCount = true,
            StockCountStatus status = StockCountStatus.Submitted, string? issue = null,
            int affectedPosition = 0, string capturedToken = "123")
        {
            _initialStatus = status;
            User.Permissions.Add(StockFlowPolicies.StockCountsReview);
            SubmittedAt = Clock.UtcNow.AddMinutes(-5);
            Count = new StockCount(Guid.NewGuid(), "DEMO-BRU", "Brussels Warehouse", "Cycle count",
                Clock.UtcNow.AddMinutes(-30), Guid.NewGuid());
            for (var i = 0; i < 3; i++)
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
                Count.Submit(SubmittedAt, SubmitterId);
                if (status == StockCountStatus.Rejected)
                    Count.Reject(Clock.UtcNow.AddMinutes(-3), Guid.NewGuid(), "Original rejection.");
                else if (status is StockCountStatus.Approved or StockCountStatus.Applied)
                    Count.Approve(Clock.UtcNow.AddMinutes(-3), Guid.NewGuid(), "Original approval.");
                if (status == StockCountStatus.Applied)
                    Count.MarkApplied(Clock.UtcNow.AddMinutes(-1), Guid.NewGuid());
            }
            _review = (Count.ReviewedAt, Count.ReviewedByUserId, Count.ReviewReason);
            var version = Guid.NewGuid();
            if (includeCount) Counts.AddTracked(Count, version);
            Command = new ApproveStockCountCommand(Count.Id, version, "Reviewed independently.");
            Handler = new ApproveStockCountCommandHandler(User, Counts, Inventories, Clock);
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
            Assert.Equal(_review, (Count.ReviewedAt, Count.ReviewedByUserId, Count.ReviewReason));
            if (_initialStatus != StockCountStatus.Draft)
            {
                Assert.Equal(SubmittedAt, Count.SubmittedAt);
                Assert.Equal(SubmitterId, Count.SubmittedByUserId);
            }
            Assert.Equal(0, Counts.ReviewSaveCallCount);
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
