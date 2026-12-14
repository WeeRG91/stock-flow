using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.RejectStockCount;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Tests;

public sealed class RejectStockCountCommandHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public async Task Reject_RecordsIndependentDecisionAndPreservesSubmittedObservations(int delayMinutes)
    {
        var f = new Fixture();
        f.Clock.UtcNow = f.SubmittedAt.AddMinutes(delayMinutes);
        using var cancellation = new CancellationTokenSource();

        await f.Handler.HandleAsync(f.Command with { Reason = "  Recount required.  " }, cancellation.Token);

        Assert.Equal(StockCountStatus.Rejected, f.Count.Status);
        Assert.Equal(f.Clock.UtcNow, f.Count.ReviewedAt);
        Assert.Equal(f.User.UserId, f.Count.ReviewedByUserId);
        Assert.Equal("Recount required.", f.Count.ReviewReason);
        Assert.Equal(f.SubmittedAt, f.Count.SubmittedAt);
        Assert.Equal(f.SubmitterId, f.Count.SubmittedByUserId);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        Assert.Null(f.Count.AppliedAt);
        Assert.Null(f.Count.AppliedByUserId);
        Assert.Same(f.Count, Assert.Single(f.Counts.SavedCounts));
        Assert.Equal(1, f.Counts.ReviewSaveCallCount);
        Assert.Equal(0, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Equal(cancellation.Token, f.Counts.ReceivedToken);
    }

    [Fact]
    public async Task Reject_ByCreatorWhoNeitherCountedNorSubmitted_IsAllowed()
    {
        var f = new Fixture();
        f.User.UserId = f.Count.CreatedByUserId;

        await f.Handler.HandleAsync(f.Command);

        Assert.Equal(StockCountStatus.Rejected, f.Count.Status);
        Assert.Equal(f.Count.CreatedByUserId, f.Count.ReviewedByUserId);
    }

    [Fact]
    public async Task Reject_WithoutCurrentInventoryAccess_PreservesHistoricalSnapshotsAndClosesSession()
    {
        var f = new Fixture(capturedVersion: "historical-version");

        await f.Handler.HandleAsync(f.Command with { Reason = "Inventory changed; start a new count." });

        Assert.Equal(StockCountStatus.Rejected, f.Count.Status);
        Assert.Equal(1, f.Counts.ReviewSaveCallCount);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
        Assert.All(f.Count.Lines, line => Assert.Equal("historical-version", line.CapturedInventoryVersion));
        // No inventory repository is supplied: rejection does not validate live snapshots.
    }

    [Fact]
    public async Task Reject_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reject_WithoutValidIdentity_DoesNotReadOrSave(bool nullUser)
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
    public async Task Reject_WithoutReviewCapability_DoesNotReadOrSave(string? permission)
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
    public async Task Reject_WithoutAccess_RejectsBeforeRequestValidation(bool anonymous)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (anonymous) f.User.UserId = null;
        var command = new RejectStockCountCommand(Guid.Empty, Guid.Empty, "");

        if (anonymous)
            await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(command));
        else
            await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(command));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reject_WithEmptyIdentifier_RejectsBeforeLookup(bool countId)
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
    public async Task Reject_WithMissingReason_RejectsBeforeLookup(string? reason)
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            f.Handler.HandleAsync(f.Command with { Reason = reason! }));

        Assert.Equal("Reason", error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Reject_WithMissingCount_DoesNotSave()
    {
        var f = new Fixture(includeCount: false);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("Stock count", error.ResourceName);
        Assert.Equal(f.Count.Id, error.ResourceId);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Reject_WithStaleCountVersion_PreservesSession()
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { ExpectedVersion = Guid.NewGuid() }));

        Assert.Equal(f.Count.Id, error.StockCountId);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Reject_WhenNotSubmitted_PreservesOriginalHistory(StockCountStatus status)
    {
        var f = new Fixture(status: status);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Reject_BySubmitterOrAnyCounter_IsForbidden(int counterPosition)
    {
        var f = new Fixture();
        f.User.UserId = counterPosition < 0
            ? f.SubmitterId
            : f.OriginalLines[counterPosition].CountedByUserId;

        await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("default")]
    [InlineData("nonUtc")]
    [InlineData("beforeSubmission")]
    public async Task Reject_WithInvalidServerClock_PreservesSubmittedSession(string scenario)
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
    public async Task Reject_WhenAlreadyCancelled_DoesNotReadOrSave()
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
    public async Task Reject_WhenSaveFails_PropagatesWithoutRetry(string scenario)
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
        Assert.Equal(StockCountStatus.Rejected, f.Count.Status);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
    }

    [Fact]
    public async Task Reject_WhenRepeated_DoesNotOverwriteTheOriginalDecision()
    {
        var f = new Fixture();
        await f.Handler.HandleAsync(f.Command);
        var reviewedAt = f.Count.ReviewedAt;
        var reviewer = f.Count.ReviewedByUserId;
        var reason = f.Count.ReviewReason;

        await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { Reason = "Replacement rejection." }));

        Assert.Equal(1, f.Counts.ReviewSaveCallCount);
        Assert.Equal(reviewedAt, f.Count.ReviewedAt);
        Assert.Equal(reviewer, f.Count.ReviewedByUserId);
        Assert.Equal(reason, f.Count.ReviewReason);
        Assert.Equal(f.OriginalLines, f.Count.Lines.ToArray());
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeStockCountRepository Counts { get; } = new();
        public FakeClock Clock { get; } = new()
        {
            UtcNow = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero)
        };
        public StockCount Count { get; }
        public Guid SubmitterId { get; } = Guid.NewGuid();
        public DateTimeOffset SubmittedAt { get; }
        public StockCountLine[] OriginalLines { get; }
        public RejectStockCountCommand Command { get; }
        public RejectStockCountCommandHandler Handler { get; }
        private readonly StockCountStatus _initialStatus;
        private readonly (DateTimeOffset? At, Guid? By, string? Reason) _review;

        public Fixture(bool includeCount = true, StockCountStatus status = StockCountStatus.Submitted,
            string capturedVersion = "123")
        {
            _initialStatus = status;
            User.Permissions.Add(StockFlowPolicies.StockCountsReview);
            SubmittedAt = Clock.UtcNow.AddMinutes(-5);
            Count = new StockCount(Guid.NewGuid(), "DEMO-BRU", "Brussels Warehouse", "Cycle count",
                Clock.UtcNow.AddMinutes(-30), Guid.NewGuid());
            for (var i = 0; i < 3; i++)
                Count.AddLine(Guid.NewGuid(), Guid.NewGuid(), $"DEMO-{i}", $"Synthetic product {i}",
                    100, 97, capturedVersion, Clock.UtcNow.AddMinutes(-20 + i * 5),
                    Guid.NewGuid(), "Shelf checked.");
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
            Command = new RejectStockCountCommand(Count.Id, version, "Recount required.");
            Handler = new RejectStockCountCommandHandler(User, Counts, Clock);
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
        }

        public void AssertNoReadsOrWrites()
        {
            Assert.Equal(0, Counts.GetCallCount);
            AssertUnchanged();
        }
    }
}
