using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.CreateStockCount;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Tests;

public sealed class CreateStockCountCommandHandlerTests
{
    [Fact]
    public async Task Create_UsesServerWarehouseSnapshotsActorAndTime_AndSavesEmptyDraft()
    {
        var f = new Fixture();
        using var cancellation = new CancellationTokenSource();

        var result = await f.Handler.HandleAsync(
            f.Command with { Reference = "  November cycle count  " }, cancellation.Token);

        var saved = Assert.Single(f.Repository.SavedCounts);
        Assert.NotEqual(Guid.Empty, result.StockCountId);
        Assert.Equal(saved.Id, result.StockCountId);
        Assert.Equal(f.Warehouse.Id, saved.WarehouseId);
        Assert.Equal(f.Warehouse.Code, saved.WarehouseCode);
        Assert.Equal(f.Warehouse.Name, saved.WarehouseName);
        Assert.Equal("November cycle count", saved.Reference);
        Assert.Equal(saved.WarehouseId, result.WarehouseId);
        Assert.Equal(saved.Reference, result.Reference);
        Assert.Equal(StockCountStatus.Draft, result.Status);
        Assert.Equal(StockCountStatus.Draft, saved.Status);
        Assert.Equal(f.Clock.UtcNow, saved.CreatedAt);
        Assert.Equal(f.Clock.UtcNow, result.CreatedAt);
        Assert.Equal(f.User.UserId, saved.CreatedByUserId);
        Assert.Equal(f.User.UserId, result.CreatedByUserId);
        Assert.Empty(saved.Lines);
        Assert.Null(saved.SubmittedAt);
        Assert.Null(saved.ReviewedAt);
        Assert.Null(saved.AppliedAt);
        Assert.Equal(1, f.Warehouses.GetByIdCallCount);
        Assert.Equal(1, f.Repository.SaveCallCount);
        Assert.Equal(cancellation.Token, f.Repository.ReceivedToken);
    }

    [Fact]
    public async Task Create_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();

        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_WithoutValidIdentity_DoesNotReadOrSave(bool nullUser)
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
    public async Task Create_WithoutManageCapability_DoesNotReadOrSave(string? otherPermission)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (otherPermission is not null) f.User.Permissions.Add(otherPermission);

        await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_WithoutAccess_RejectsBeforeValidatingRequestDetails(bool anonymous)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (anonymous) f.User.UserId = null;
        var command = new CreateStockCountCommand(Guid.Empty, "");

        if (anonymous)
            await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(command));
        else
            await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(command));

        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Create_WithEmptyWarehouseId_RejectsBeforeLookup()
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            f.Handler.HandleAsync(f.Command with { WarehouseId = Guid.Empty }));

        Assert.Equal("WarehouseId", error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n ")]
    public async Task Create_WithMissingReference_RejectsBeforeLookup(string? reference)
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<RequestValidationException>(() =>
            f.Handler.HandleAsync(f.Command with { Reference = reference! }));

        Assert.Equal("Reference", error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Create_WithMissingWarehouse_ReturnsResourceFailureWithoutSaving()
    {
        var f = new Fixture(includeWarehouse: false);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("Warehouse", error.ResourceName);
        Assert.Equal(f.Command.WarehouseId, error.ResourceId);
        Assert.Equal(1, f.Warehouses.GetByIdCallCount);
        Assert.Equal(0, f.Repository.SaveCallCount);
        Assert.Empty(f.Repository.SavedCounts);
    }

    [Fact]
    public async Task Create_WithInactiveWarehouse_RejectsWithoutSaving()
    {
        var f = new Fixture();
        f.Warehouse.Deactivate();

        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(1, f.Warehouses.GetByIdCallCount);
        Assert.Equal(0, f.Repository.SaveCallCount);
        Assert.Empty(f.Repository.SavedCounts);
    }

    [Fact]
    public async Task Create_WhenAlreadyCancelled_DoesNotReadOrSave()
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
    [InlineData("positiveOffset")]
    [InlineData("negativeOffset")]
    public async Task Create_WithInvalidServerClock_DoesNotSave(string scenario)
    {
        var f = new Fixture();
        f.Clock.UtcNow = scenario switch
        {
            "default" => default,
            "positiveOffset" => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(2)),
            _ => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(-3))
        };

        await Assert.ThrowsAsync<ArgumentException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(0, f.Repository.SaveCallCount);
        Assert.Empty(f.Repository.SavedCounts);
    }

    [Theory]
    [InlineData("unexpected")]
    [InlineData("io")]
    [InlineData("cancelled")]
    public async Task Create_WhenSaveFails_PropagatesFailureWithoutRetry(string scenario)
    {
        var f = new Fixture();
        Exception failure = scenario switch
        {
            "io" => new IOException("Simulated storage failure"),
            "cancelled" => new OperationCanceledException("Simulated cancellation"),
            _ => new InvalidOperationException("Simulated persistence failure")
        };
        f.Repository.SaveException = failure;

        var error = await Record.ExceptionAsync(() => f.Handler.HandleAsync(f.Command));

        Assert.Same(failure, error);
        Assert.Equal(1, f.Repository.SaveCallCount);
        Assert.Empty(f.Repository.SavedCounts);
    }

    [Fact]
    public async Task Create_WhenExplicitlyCalledTwice_CreatesDistinctSessionsRatherThanClaimingReplayProtection()
    {
        var f = new Fixture();

        var first = await f.Handler.HandleAsync(f.Command);
        var second = await f.Handler.HandleAsync(f.Command);

        Assert.NotEqual(first.StockCountId, second.StockCountId);
        Assert.Equal(2, f.Repository.SaveCallCount);
        Assert.Equal(2, f.Repository.SavedCounts.Count);
        Assert.All(f.Repository.SavedCounts, count => Assert.Empty(count.Lines));
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeWarehouseRepository Warehouses { get; } = new();
        public FakeStockCountRepository Repository { get; } = new();
        public FakeClock Clock { get; } = new();
        public Warehouse Warehouse { get; } = new("DEMO-BRU", "[DEMO] Brussels Warehouse", "Brussels");
        public CreateStockCountCommand Command { get; }
        public CreateStockCountCommandHandler Handler { get; }

        public Fixture(bool includeWarehouse = true)
        {
            User.Permissions.Add(StockFlowPolicies.StockCountsManage);
            if (includeWarehouse) Warehouses.Add(Warehouse);
            Command = new CreateStockCountCommand(Warehouse.Id, "November cycle count");
            Handler = new CreateStockCountCommandHandler(User, Warehouses, Repository, Clock);
        }

        public void AssertNoReadsOrWrites()
        {
            Assert.Equal(0, Warehouses.GetByIdCallCount);
            Assert.Equal(0, Repository.SaveCallCount);
            Assert.Empty(Repository.SavedCounts);
        }
    }
}
