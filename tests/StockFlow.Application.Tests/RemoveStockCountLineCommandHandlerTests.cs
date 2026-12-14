using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.RemoveStockCountLine;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Tests;

public sealed class RemoveStockCountLineCommandHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Remove_DeletesOnlyRequestedObservationAndSavesDraft(int position)
    {
        var f = new Fixture();
        using var cancellation = new CancellationTokenSource();
        var retained = f.OriginalLines.Where((_, index) => index != position).ToArray();

        await f.Handler.HandleAsync(f.Command with
        {
            StockCountLineId = f.OriginalLines[position].Id
        }, cancellation.Token);

        Assert.Same(f.Count, Assert.Single(f.Repository.SavedCounts));
        Assert.Equal(retained, f.Count.Lines.ToArray());
        Assert.Equal(StockCountStatus.Draft, f.Count.Status);
        Assert.Equal(1, f.Repository.GetCallCount);
        Assert.Equal(f.Count.Id, f.Repository.ReceivedCountId);
        Assert.Equal(1, f.Repository.SaveCallCount);
        Assert.Equal(cancellation.Token, f.Repository.ReceivedToken);
        Assert.Null(f.Count.SubmittedAt);
        Assert.Null(f.Count.ReviewedAt);
        Assert.Null(f.Count.AppliedAt);
    }

    [Fact]
    public async Task Remove_WithLastObservation_SavesAnEmptyDraft()
    {
        var f = new Fixture(lineCount: 1);

        await f.Handler.HandleAsync(f.Command);

        Assert.Empty(f.Count.Lines);
        Assert.Equal(StockCountStatus.Draft, f.Count.Status);
        Assert.Equal(1, f.Repository.SaveCallCount);
        Assert.Same(f.Count, Assert.Single(f.Repository.SavedCounts));
    }

    [Fact]
    public async Task Remove_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remove_WithoutValidIdentity_DoesNotReadOrSave(bool nullUser)
    {
        var f = new Fixture();
        f.User.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.StockCountsRead)]
    [InlineData(StockFlowPolicies.StockCountsSubmit)]
    [InlineData(StockFlowPolicies.StockCountsReview)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    [InlineData(StockFlowPolicies.InventoryReceive)]
    public async Task Remove_WithoutManageCapability_DoesNotReadOrSave(string? permission)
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
    public async Task Remove_WithoutAccess_RejectsBeforeValidatingRequest(bool anonymous)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (anonymous) f.User.UserId = null;
        var command = new RemoveStockCountLineCommand(Guid.Empty, Guid.Empty, Guid.Empty);

        if (anonymous)
            await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(command));
        else
            await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(command));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData("StockCountId")]
    [InlineData("ExpectedVersion")]
    [InlineData("StockCountLineId")]
    public async Task Remove_WithEmptyIdentifier_RejectsBeforeLookup(string field)
    {
        var f = new Fixture();
        var command = field switch
        {
            "StockCountId" => f.Command with { StockCountId = Guid.Empty },
            "ExpectedVersion" => f.Command with { ExpectedVersion = Guid.Empty },
            _ => f.Command with { StockCountLineId = Guid.Empty }
        };

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => f.Handler.HandleAsync(command));

        Assert.Equal(field, error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Remove_WithMissingCount_ReturnsResourceFailureWithoutSaving()
    {
        var f = new Fixture(includeCount: false);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("Stock count", error.ResourceName);
        Assert.Equal(f.Count.Id, error.ResourceId);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Remove_WithStaleVersion_ConflictsWithoutRemovingLine()
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { ExpectedVersion = Guid.NewGuid() }));

        Assert.Equal(f.Count.Id, error.StockCountId);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Remove_WhenCountIsNotDraft_PreservesHistory(StockCountStatus status)
    {
        var f = new Fixture(status: status);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Fact]
    public async Task Remove_WithUnknownLine_ReturnsResourceFailureWithoutSaving()
    {
        var f = new Fixture();
        var unknownId = Guid.NewGuid();

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() =>
            f.Handler.HandleAsync(f.Command with { StockCountLineId = unknownId }));

        Assert.Equal("Stock count line", error.ResourceName);
        Assert.Equal(unknownId, error.ResourceId);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Remove_WithAnotherCountsLine_PreservesBothCounts()
    {
        var f = new Fixture();
        var other = new StockCount(f.Count.WarehouseId, "DEMO-BRU", "Brussels Warehouse",
            "Other count", f.Count.CreatedAt, Guid.NewGuid());
        var foreignLineId = other.AddLine(Guid.NewGuid(), Guid.NewGuid(), "OTHER", "Other product",
            10, 10, "other-version", f.Count.CreatedAt, Guid.NewGuid(), "Checked.");
        var foreignLine = Assert.Single(other.Lines);
        f.Repository.AddTracked(other, Guid.NewGuid());

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() =>
            f.Handler.HandleAsync(f.Command with { StockCountLineId = foreignLineId }));

        Assert.Equal(foreignLineId, error.ResourceId);
        Assert.Same(foreignLine, Assert.Single(other.Lines));
        Assert.Equal(1, f.Repository.GetCallCount);
        Assert.Equal(f.Count.Id, f.Repository.ReceivedCountId);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Remove_WhenAlreadyCancelled_DoesNotReadOrSave()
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
    public async Task Remove_WhenSaveFails_PropagatesWithoutRetry(string scenario)
    {
        var f = new Fixture();
        Exception failure = scenario switch
        {
            "conflict" => new StockCountConflictException(f.Count.Id, "Simulated concurrent edit"),
            "cancelled" => new OperationCanceledException("Simulated cancellation"),
            _ => new InvalidOperationException("Simulated save failure")
        };
        f.Repository.SaveException = failure;

        Assert.Same(failure, await Record.ExceptionAsync(() => f.Handler.HandleAsync(f.Command)));

        Assert.Equal(1, f.Repository.SaveCallCount);
        Assert.Empty(f.Repository.SavedCounts);
        // Fakes cannot roll back mutated aggregates. Discard the failed operation's scope.
        Assert.Equal(f.OriginalLines.Skip(1).ToArray(), f.Count.Lines.ToArray());
    }

    [Fact]
    public async Task Remove_WhenRepeatedWithOldVersion_ConflictsWithoutRemovingAnotherLine()
    {
        var f = new Fixture();
        await f.Handler.HandleAsync(f.Command);
        var remaining = f.Count.Lines.ToArray();

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(remaining, f.Count.Lines.ToArray());
        Assert.Equal(1, f.Repository.SaveCallCount);
    }

    [Fact]
    public async Task Remove_WithFreshVersion_CanRemoveAnotherDraftObservation()
    {
        var f = new Fixture();
        await f.Handler.HandleAsync(f.Command);
        var loaded = await f.Repository.GetByIdAsync(f.Count.Id);
        Assert.NotNull(loaded);

        await f.Handler.HandleAsync(f.Command with
        {
            ExpectedVersion = loaded.Value.Version,
            StockCountLineId = f.OriginalLines[1].Id
        });

        Assert.Same(f.OriginalLines[2], Assert.Single(f.Count.Lines));
        Assert.Equal(2, f.Repository.SaveCallCount);
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeStockCountRepository Repository { get; } = new();
        public StockCount Count { get; }
        public StockCountLine[] OriginalLines { get; }
        public RemoveStockCountLineCommand Command { get; }
        public RemoveStockCountLineCommandHandler Handler { get; }
        private readonly StockCountStatus _initialStatus;

        public Fixture(bool includeCount = true, int lineCount = 3,
            StockCountStatus status = StockCountStatus.Draft)
        {
            _initialStatus = status;
            User.Permissions.Add(StockFlowPolicies.StockCountsManage);
            var createdAt = new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero);
            Count = new StockCount(Guid.NewGuid(), "DEMO-BRU", "Brussels Warehouse",
                "Cycle count", createdAt, User.UserId!.Value);
            for (var i = 0; i < lineCount; i++)
                Count.AddLine(Guid.NewGuid(), Guid.NewGuid(), $"PRODUCT-{i}", $"Synthetic product {i}",
                    100, 97, $"version-{i}", createdAt, Guid.NewGuid(), "Shelf checked.");
            OriginalLines = Count.Lines.ToArray();
            if (status != StockCountStatus.Draft)
            {
                Count.Submit(createdAt.AddMinutes(5), User.UserId.Value);
                if (status == StockCountStatus.Rejected)
                    Count.Reject(createdAt.AddMinutes(10), Guid.NewGuid(), "Recount required.");
                else if (status is StockCountStatus.Approved or StockCountStatus.Applied)
                    Count.Approve(createdAt.AddMinutes(10), Guid.NewGuid(), "Reviewed.");
                if (status == StockCountStatus.Applied)
                    Count.MarkApplied(createdAt.AddMinutes(15), Guid.NewGuid());
            }
            var version = Guid.NewGuid();
            if (includeCount) Repository.AddTracked(Count, version);
            Command = new RemoveStockCountLineCommand(Count.Id, version, OriginalLines[0].Id);
            Handler = new RemoveStockCountLineCommandHandler(User, Repository);
        }

        public void AssertUnchanged()
        {
            Assert.Equal(_initialStatus, Count.Status);
            Assert.Equal(OriginalLines, Count.Lines.ToArray());
            Assert.Equal(0, Repository.SaveCallCount);
            Assert.Empty(Repository.SavedCounts);
        }

        public void AssertNoReadsOrWrites()
        {
            Assert.Equal(0, Repository.GetCallCount);
            AssertUnchanged();
        }
    }
}
