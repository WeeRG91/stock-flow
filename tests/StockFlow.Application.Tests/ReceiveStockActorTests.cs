using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Inventory.ReceiveStock;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests;

public sealed class ReceiveStockActorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Receive_RecordsAuthenticatedActorForNewAndExistingInventory(bool existing)
    {
        var scenario = new Scenario();
        if (existing)
        {
            var inventory = new InventoryEntity(scenario.Product.Id, scenario.Warehouse.Id);
            inventory.ReceiveStock(5, "Earlier stock", scenario.Clock.UtcNow);
            inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(item => item.Id).ToArray());
            scenario.Inventories.Add(inventory);
        }

        await scenario.Handler().HandleAsync(scenario.Command);

        var saved = scenario.Inventories.LastSavedInventory;
        Assert.NotNull(saved);
        var movement = Assert.Single(saved.PendingMovements);
        Assert.Equal(scenario.User.UserId, movement.ActorUserId);
        Assert.Equal("Manual stock receipt", movement.Reason);
        Assert.Equal(existing ? 8 : 3, saved.QuantityOnHand);
        Assert.Single(scenario.Notifier.Notifications);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Receive_MissingIdentityRejectedBeforeValidationOrRepositories(bool nullIdentity)
    {
        var scenario = new Scenario();
        scenario.User.UserId = nullIdentity ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => scenario.Handler()
            .HandleAsync(new ReceiveStockCommand(Guid.Empty, Guid.Empty, 0)));
        scenario.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.InventoryRead)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    public async Task Receive_RequiresReceivePermissionBeforeValidationOrRepositories(string? permission)
    {
        var scenario = new Scenario();
        scenario.User.Permissions.Clear();
        if (permission is not null) scenario.User.Permissions.Add(permission);
        await Assert.ThrowsAsync<PermissionDeniedException>(() => scenario.Handler()
            .HandleAsync(new ReceiveStockCommand(Guid.Empty, Guid.Empty, 0)));
        scenario.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Receive_CancellationDuringPermissionCheckPreventsReadsAndWrites()
    {
        var scenario = new Scenario();
        using var cancellation = new CancellationTokenSource();
        var user = new CancellingUser(cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scenario.Handler(user)
            .HandleAsync(scenario.Command, cancellation.Token));
        Assert.Equal(StockFlowPolicies.InventoryReceive, user.Permission);
        Assert.Equal(cancellation.Token, user.Token);
        scenario.AssertNoReadsOrWrites();
    }

    [Fact]
    public void Constructor_RejectsMissingCurrentUser()
    {
        var scenario = new Scenario();
        Assert.Throws<ArgumentNullException>("currentUser", () => new ReceiveStockCommandHandler(
            null!, scenario.Products, scenario.Warehouses, scenario.Inventories, scenario.Clock, scenario.Notifier));
    }

    private sealed class Scenario
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public Product Product { get; } = new("Office chair", "CHAIR");
        public Warehouse Warehouse { get; } = new("BRU", "Brussels", "Belgium");
        public FakeProductRepository Products { get; } = new();
        public FakeWarehouseRepository Warehouses { get; } = new();
        public FakeInventoryRepository Inventories { get; } = new();
        public FakeClock Clock { get; } = new();
        public FakeInventoryChangeNotifier Notifier { get; } = new();
        public ReceiveStockCommand Command => new(Product.Id, Warehouse.Id, 3);

        public Scenario()
        {
            User.Permissions.Add(StockFlowPolicies.InventoryReceive);
            Products.Add(Product);
            Warehouses.Add(Warehouse);
        }

        public ReceiveStockCommandHandler Handler(ICurrentUser? user = null) =>
            new(user ?? User, Products, Warehouses, Inventories, Clock, Notifier);

        public void AssertNoReadsOrWrites()
        {
            Assert.Equal(0, Products.GetByIdCallCount);
            Assert.Equal(0, Warehouses.GetByIdCallCount);
            Assert.Equal(0, Inventories.GetCallCount);
            Assert.Equal(0, Inventories.SaveCallCount);
            Assert.Empty(Notifier.Notifications);
        }
    }

    private sealed class CancellingUser(CancellationTokenSource cancellation) : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Permission { get; private set; }
        public CancellationToken Token { get; private set; }

        public Task<bool> HasPermissionAsync(string permission, CancellationToken cancellationToken = default)
        {
            Permission = permission;
            Token = cancellationToken;
            cancellation.Cancel();
            return Task.FromResult(true);
        }
    }
}
