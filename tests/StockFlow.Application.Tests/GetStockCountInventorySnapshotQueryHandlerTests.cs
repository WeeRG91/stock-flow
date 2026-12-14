using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.GetStockCountInventorySnapshot;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests;

public sealed class GetStockCountInventorySnapshotQueryHandlerTests
{
    [Theory]
    [InlineData("123")]
    [InlineData("4294967295")]
    [InlineData("opaque-VERSION")]
    public async Task Snapshot_ReturnsTrustedBaselineAndVersionsWithoutMutation(string version)
    {
        var fixture = new Fixture(inventoryVersion: version);
        using var cancellation = new CancellationTokenSource();

        var result = await fixture.Handler.HandleAsync(fixture.Query, cancellation.Token);

        Assert.Equal(fixture.Count.Id, result.StockCountId);
        Assert.Equal(fixture.CountVersion, result.StockCountVersion);
        Assert.Equal(fixture.Inventory.Id, result.InventoryId);
        Assert.Equal(fixture.Product.Id, result.ProductId);
        Assert.Equal(fixture.Product.Sku, result.ProductSku);
        Assert.Equal(fixture.Product.Name, result.ProductName);
        Assert.Equal(fixture.Warehouse.Id, result.WarehouseId);
        Assert.Equal(100, result.QuantityOnHand);
        Assert.Equal(30, result.QuantityReserved);
        Assert.Equal(version, result.InventoryVersion);
        Assert.Equal(cancellation.Token, fixture.Counts.ReceivedToken);
        Assert.Equal(1, fixture.Counts.GetCallCount);
        Assert.Equal(1, fixture.Inventories.GetCallCount);
        fixture.AssertUnchanged();
    }

    [Fact]
    public async Task Snapshot_NullQueryDoesNotRead()
    {
        var fixture = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => fixture.Handler.HandleAsync(null!));
        fixture.AssertNoReads();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_InvalidUserDoesNotRead(bool nullUser)
    {
        var fixture = new Fixture();
        fixture.User.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => fixture.Handler.HandleAsync(fixture.Query));
        fixture.AssertNoReads();
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.StockCountsRead)]
    [InlineData(StockFlowPolicies.StockCountsSubmit)]
    [InlineData(StockFlowPolicies.StockCountsReview)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    [InlineData(StockFlowPolicies.InventoryRead)]
    public async Task Snapshot_RequiresManageCapability(string? capability)
    {
        var fixture = new Fixture();
        fixture.User.Permissions.Clear();
        if (capability is not null) fixture.User.Permissions.Add(capability);
        await Assert.ThrowsAsync<PermissionDeniedException>(() => fixture.Handler.HandleAsync(fixture.Query));
        fixture.AssertNoReads();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_EmptyIdentifierRejectedBeforeLookup(bool countId)
    {
        var fixture = new Fixture();
        var query = countId
            ? fixture.Query with { StockCountId = Guid.Empty }
            : fixture.Query with { InventoryId = Guid.Empty };

        var failure = await Assert.ThrowsAsync<RequestValidationException>(() => fixture.Handler.HandleAsync(query));

        Assert.Equal(countId ? "StockCountId" : "InventoryId", failure.FieldName);
        fixture.AssertNoReads();
    }

    [Fact]
    public async Task Snapshot_CancelledRequestDoesNotRead()
    {
        var fixture = new Fixture();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Handler.HandleAsync(fixture.Query, cancellation.Token));
        fixture.AssertNoReads();
    }

    [Theory]
    [InlineData("Stock count")]
    [InlineData("Inventory")]
    [InlineData("Warehouse")]
    [InlineData("Product")]
    public async Task Snapshot_MissingResourceReturnsMeaningfulFailure(string missing)
    {
        var fixture = new Fixture(missing: missing);

        var failure = await Assert.ThrowsAsync<ResourceNotFoundException>(() => fixture.Handler.HandleAsync(fixture.Query));

        Assert.Equal(missing, failure.ResourceName);
        var expectedId = missing switch
        {
            "Stock count" => fixture.Count.Id,
            "Inventory" => fixture.Inventory.Id,
            "Warehouse" => fixture.Warehouse.Id,
            _ => fixture.Product.Id
        };
        Assert.Equal(expectedId, failure.ResourceId);
        fixture.AssertUnchanged();
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Snapshot_NonDraftDoesNotReadInventory(StockCountStatus status)
    {
        var fixture = new Fixture(status: status);
        var failure = await Assert.ThrowsAsync<StockCountConflictException>(() => fixture.Handler.HandleAsync(fixture.Query));
        Assert.Equal(fixture.Count.Id, failure.StockCountId);
        Assert.Equal(0, fixture.Inventories.GetCallCount);
        fixture.AssertUnchanged();
    }

    [Fact]
    public async Task Snapshot_ForeignWarehouseRejectedBeforeCatalogLookups()
    {
        var fixture = new Fixture(foreignWarehouse: true);
        var failure = await Assert.ThrowsAsync<RequestValidationException>(() => fixture.Handler.HandleAsync(fixture.Query));
        Assert.Equal("InventoryId", failure.FieldName);
        Assert.Equal(0, fixture.Products.GetByIdCallCount);
        Assert.Equal(0, fixture.Warehouses.GetByIdCallCount);
        fixture.AssertUnchanged();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_DuplicateInventoryOrProductRequiresRemovingObservation(bool sameInventory)
    {
        var fixture = new Fixture(duplicate: sameInventory ? "inventory" : "product");
        await Assert.ThrowsAsync<StockCountConflictException>(() => fixture.Handler.HandleAsync(fixture.Query));
        fixture.AssertUnchanged();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_InactiveCatalogResourceRejected(bool product)
    {
        var fixture = new Fixture();
        if (product) fixture.Product.Deactivate();
        else fixture.Warehouse.Deactivate();

        await Assert.ThrowsAsync<BusinessRuleException>(() => fixture.Handler.HandleAsync(fixture.Query));

        fixture.AssertUnchanged();
    }

    [Fact]
    public async Task Snapshot_RepeatedReadsDoNotAddObservationsOrAdvanceCountVersion()
    {
        var fixture = new Fixture();
        var first = await fixture.Handler.HandleAsync(fixture.Query);
        var second = await fixture.Handler.HandleAsync(fixture.Query);
        Assert.Equal(first, second);
        fixture.AssertUnchanged();
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeStockCountRepository Counts { get; } = new();
        public FakeInventoryRepository Inventories { get; } = new();
        public FakeProductRepository Products { get; } = new();
        public FakeWarehouseRepository Warehouses { get; } = new();
        public Product Product { get; } = new("Office chair", "CHAIR");
        public Warehouse Warehouse { get; } = new("BRU", "Brussels", "Belgium");
        public Guid CountVersion { get; } = Guid.NewGuid();
        public StockCount Count { get; }
        public InventoryEntity Inventory { get; }
        public GetStockCountInventorySnapshotQuery Query { get; }
        public GetStockCountInventorySnapshotQueryHandler Handler { get; }
        private readonly StockCountLine[] _lines;
        private readonly StockMovement[] _movements;
        private readonly StockCountStatus _status;

        public Fixture(string? missing = null, StockCountStatus status = StockCountStatus.Draft,
            bool foreignWarehouse = false, string? duplicate = null, string inventoryVersion = "123")
        {
            var time = new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
            User.Permissions.Add(StockFlowPolicies.StockCountsManage);
            Count = new StockCount(Warehouse.Id, Warehouse.Code, Warehouse.Name, "Physical count", time, User.UserId!.Value);
            Inventory = new InventoryEntity(Product.Id, foreignWarehouse ? Guid.NewGuid() : Warehouse.Id);
            Inventory.ReceiveStock(100, "Initial receipt", time);
            Inventory.ReserveStock(30);
            _movements = Inventory.PendingMovements.ToArray();
            if (duplicate is not null || status != StockCountStatus.Draft)
                Count.AddLine(duplicate == "inventory" ? Inventory.Id : Guid.NewGuid(),
                    duplicate == "product" ? Product.Id : Guid.NewGuid(), "OTHER", "Other product", 10, 10,
                    "older", time.AddMinutes(1), Guid.NewGuid(), "Already counted");
            if (status != StockCountStatus.Draft)
                Count.Submit(time.AddMinutes(2), Guid.NewGuid());
            if (status is StockCountStatus.Approved or StockCountStatus.Applied)
                Count.Approve(time.AddMinutes(3), Guid.NewGuid(), "Reviewed");
            if (status == StockCountStatus.Rejected)
                Count.Reject(time.AddMinutes(3), Guid.NewGuid(), "Recount");
            if (status == StockCountStatus.Applied)
                Count.MarkApplied(time.AddMinutes(4), Guid.NewGuid());
            _lines = Count.Lines.ToArray();
            _status = Count.Status;
            if (missing != "Stock count") Counts.AddTracked(Count, CountVersion);
            if (missing != "Inventory") Inventories.Add(Inventory, inventoryVersion);
            if (missing != "Product") Products.Add(Product);
            if (missing != "Warehouse") Warehouses.Add(Warehouse);
            Query = new(Count.Id, Inventory.Id);
            Handler = new(User, Counts, Inventories, Products, Warehouses);
        }

        public void AssertUnchanged()
        {
            Assert.Equal(_status, Count.Status);
            Assert.Equal(_lines, Count.Lines.ToArray());
            Assert.Equal(100, Inventory.QuantityOnHand);
            Assert.Equal(30, Inventory.QuantityReserved);
            Assert.Equal(_movements, Inventory.PendingMovements.ToArray());
            Assert.Empty(Counts.SavedCounts);
            Assert.Equal(0, Counts.SaveCallCount);
            Assert.Equal(0, Counts.SubmissionSaveCallCount);
            Assert.Equal(0, Counts.ReviewSaveCallCount);
            Assert.Equal(0, Counts.ApplicationSaveCallCount);
            Assert.Equal(0, Inventories.SaveCallCount);
        }

        public void AssertNoReads()
        {
            Assert.Equal(0, Counts.GetCallCount);
            Assert.Equal(0, Inventories.GetCallCount);
            Assert.Equal(0, Products.GetByIdCallCount);
            Assert.Equal(0, Warehouses.GetByIdCallCount);
            AssertUnchanged();
        }
    }
}
