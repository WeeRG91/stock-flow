using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.AddStockCountLine;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests;

public sealed class AddStockCountLineCommandHandlerTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(97)]
    [InlineData(100)]
    [InlineData(105)]
    [InlineData(int.MaxValue)]
    public async Task Add_RecordsPhysicalObservationAndServerSnapshot_WithoutChangingInventory(int counted)
    {
        var f = new Fixture();
        using var cancellation = new CancellationTokenSource();

        var result = await f.Handler.HandleAsync(
            f.Command with { CountedQuantity = counted, Notes = "  Shelf counted twice.  " }, cancellation.Token);

        var saved = Assert.Single(f.Counts.SavedCounts);
        Assert.Same(f.Count, saved);
        Assert.Equal(f.OriginalLines.Length + 1, saved.Lines.Count);
        Assert.Equal(f.OriginalLines, saved.Lines.Take(f.OriginalLines.Length).ToArray());
        var line = saved.Lines.Last();
        Assert.NotEqual(Guid.Empty, line.Id);
        Assert.Equal(f.Count.Id, result.StockCountId);
        Assert.Equal(line.Id, result.StockCountLineId);
        Assert.Equal(f.Inventory.Id, line.InventoryId);
        Assert.Equal(f.Inventory.Id, result.InventoryId);
        Assert.Equal(f.Product.Id, line.ProductId);
        Assert.Equal(f.Product.Name, line.ProductName);
        Assert.Equal(f.Product.Sku, line.ProductSku);
        Assert.Equal(100, line.CapturedQuantityOnHand);
        Assert.Equal(100, result.CapturedQuantityOnHand);
        Assert.Equal(counted, line.CountedQuantity);
        Assert.Equal(counted, result.CountedQuantity);
        Assert.Equal(counted - 100, result.Variance);
        Assert.Equal("123", line.CapturedInventoryVersion);
        Assert.Equal("123", result.CapturedInventoryVersion);
        Assert.Equal(f.Clock.UtcNow, line.CountedAt);
        Assert.Equal(f.Clock.UtcNow, result.CountedAt);
        Assert.Equal(f.User.UserId, line.CountedByUserId);
        Assert.Equal(f.User.UserId, result.CountedByUserId);
        Assert.Equal("Shelf counted twice.", line.Notes);
        Assert.Equal(StockCountStatus.Draft, saved.Status);
        Assert.Equal(1, f.Counts.SaveCallCount);
        Assert.Equal(cancellation.Token, f.Counts.ReceivedToken);
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Add_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_WithoutValidUser_DoesNotReadOrSave(bool nullUser)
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
    public async Task Add_WithoutManageCapability_DoesNotReadOrSave(string? permission)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (permission is not null) f.User.Permissions.Add(permission);
        await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData("countId", "StockCountId")]
    [InlineData("countVersion", "ExpectedVersion")]
    [InlineData("inventoryId", "InventoryId")]
    [InlineData("nullVersion", "ExpectedInventoryVersion")]
    [InlineData("emptyVersion", "ExpectedInventoryVersion")]
    [InlineData("blankVersion", "ExpectedInventoryVersion")]
    [InlineData("nullNotes", "Notes")]
    [InlineData("emptyNotes", "Notes")]
    [InlineData("blankNotes", "Notes")]
    [InlineData("negative", "CountedQuantity")]
    [InlineData("minimum", "CountedQuantity")]
    public async Task Add_WithInvalidCommand_RejectsBeforeReading(string scenario, string field)
    {
        var f = new Fixture();
        var command = scenario switch
        {
            "countId" => f.Command with { StockCountId = Guid.Empty },
            "countVersion" => f.Command with { ExpectedVersion = Guid.Empty },
            "inventoryId" => f.Command with { InventoryId = Guid.Empty },
            "nullVersion" => f.Command with { ExpectedInventoryVersion = null! },
            "emptyVersion" => f.Command with { ExpectedInventoryVersion = "" },
            "blankVersion" => f.Command with { ExpectedInventoryVersion = " \t " },
            "nullNotes" => f.Command with { Notes = null! },
            "emptyNotes" => f.Command with { Notes = "" },
            "blankNotes" => f.Command with { Notes = " \t " },
            "negative" => f.Command with { CountedQuantity = -1 },
            _ => f.Command with { CountedQuantity = int.MinValue }
        };

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => f.Handler.HandleAsync(command));

        Assert.Equal(field, error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData("Stock count")]
    [InlineData("Inventory")]
    [InlineData("Warehouse")]
    [InlineData("Product")]
    public async Task Add_WithMissingResource_PreservesBothAggregates(string resource)
    {
        var f = new Fixture(missing: resource);

        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(resource, error.ResourceName);
        Assert.Equal(resource switch
        {
            "Stock count" => f.Count.Id,
            "Inventory" => f.Inventory.Id,
            "Warehouse" => f.Warehouse.Id,
            _ => f.Product.Id
        }, error.ResourceId);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Add_WithStaleCountVersion_RejectsBeforeInventoryLookup()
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
    public async Task Add_WhenCountIsNotDraft_RejectsBeforeInventoryLookup(StockCountStatus status)
    {
        var f = new Fixture(status: status);

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(0, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("124")]
    [InlineData("00123")]
    [InlineData(" 123 ")]
    [InlineData("123 ")]
    public async Task Add_WithNonmatchingInventoryToken_RequiresRecountWithoutNormalizingToken(string token)
    {
        var f = new Fixture();

        var error = await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { ExpectedInventoryVersion = token }));

        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(0, f.Products.GetByIdCallCount);
        Assert.Equal(0, f.Warehouses.GetByIdCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Add_WithInventoryFromAnotherWarehouse_RejectsBeforeCatalogLookup()
    {
        var f = new Fixture(foreignWarehouse: true);

        var error = await Assert.ThrowsAsync<RequestValidationException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal("InventoryId", error.FieldName);
        Assert.Equal(0, f.Products.GetByIdCallCount);
        Assert.Equal(0, f.Warehouses.GetByIdCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_WithDuplicateInventoryOrProduct_PreservesExistingObservation(bool sameInventory)
    {
        var f = new Fixture();
        f.Count.AddLine(sameInventory ? f.Inventory.Id : Guid.NewGuid(), f.Product.Id,
            f.Product.Sku, f.Product.Name, 100, 99, "123", f.Clock.UtcNow, Guid.NewGuid(), "Earlier observation.");
        var original = f.Count.Lines.ToArray();

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(original, f.Count.Lines.ToArray());
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Empty(f.Counts.SavedCounts);
        f.AssertInventoryUnchanged();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_WithInactiveProductOrWarehouse_DoesNotAddObservation(bool product)
    {
        var f = new Fixture();
        if (product) f.Product.Deactivate();
        else f.Warehouse.Deactivate();

        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Fact]
    public async Task Add_WhenAlreadyCancelled_DoesNotReadOrSave()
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
    public async Task Add_WithInvalidServerClock_DoesNotMutateCount(string scenario)
    {
        var f = new Fixture();
        f.Clock.UtcNow = scenario switch
        {
            "default" => default,
            "nonUtc" => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(2)),
            _ => f.Count.CreatedAt.AddTicks(-1)
        };

        await Assert.ThrowsAnyAsync<ArgumentException>(() => f.Handler.HandleAsync(f.Command));

        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("conflict")]
    [InlineData("unexpected")]
    [InlineData("cancelled")]
    public async Task Add_WhenSaveFails_PropagatesFailureWithoutRetryOrInventorySave(string scenario)
    {
        var f = new Fixture();
        Exception failure = scenario switch
        {
            "conflict" => new StockCountConflictException(f.Count.Id, "Simulated concurrent edit"),
            "cancelled" => new OperationCanceledException("Simulated cancellation"),
            _ => new InvalidOperationException("Simulated persistence failure")
        };
        f.Counts.SaveException = failure;

        Assert.Same(failure, await Record.ExceptionAsync(() => f.Handler.HandleAsync(f.Command)));

        Assert.Equal(1, f.Counts.SaveCallCount);
        Assert.Empty(f.Counts.SavedCounts);
        // A fake does not roll back mutated objects. Discard the failed operation's scope.
        Assert.Equal(f.OriginalLines.Length + 1, f.Count.Lines.Count);
        Assert.Equal(f.OriginalLines, f.Count.Lines.Take(f.OriginalLines.Length).ToArray());
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Add_WhenRepeatedWithOldCountVersion_RejectsWithoutAddingAnotherLine()
    {
        var f = new Fixture();
        var first = await f.Handler.HandleAsync(f.Command);
        var lines = f.Count.Lines.ToArray();

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(lines, f.Count.Lines.ToArray());
        Assert.Equal(first.StockCountLineId, f.Count.Lines.Last().Id);
        Assert.Equal(1, f.Counts.SaveCallCount);
        Assert.Equal(1, f.Inventories.GetCallCount);
        f.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Add_WithFreshCountVersionAndAnotherProduct_PreservesEarlierObservations()
    {
        var f = new Fixture();
        var first = await f.Handler.HandleAsync(f.Command);
        var firstLine = f.Count.Lines.Last();
        var product = new Product("Other synthetic product", "DEMO-OTHER");
        var inventory = new InventoryEntity(product.Id, f.Warehouse.Id);
        f.Products.Add(product);
        f.Inventories.Add(inventory, "456");
        var loaded = await f.Counts.GetByIdAsync(f.Count.Id);
        Assert.NotNull(loaded);

        var second = await f.Handler.HandleAsync(f.Command with
        {
            ExpectedVersion = loaded.Value.Version,
            InventoryId = inventory.Id,
            ExpectedInventoryVersion = "456",
            CountedQuantity = 0
        });

        Assert.Equal(f.OriginalLines.Length + 2, f.Count.Lines.Count);
        Assert.Same(firstLine, f.Count.Lines[f.OriginalLines.Length]);
        Assert.NotEqual(first.StockCountLineId, second.StockCountLineId);
        Assert.Equal(0, second.Variance);
        Assert.Equal(2, f.Counts.SaveCallCount);
        Assert.Empty(inventory.PendingMovements);
        Assert.Equal(0, inventory.QuantityOnHand);
        f.AssertInventoryUnchanged();
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeStockCountRepository Counts { get; } = new();
        public FakeInventoryRepository Inventories { get; } = new();
        public FakeProductRepository Products { get; } = new();
        public FakeWarehouseRepository Warehouses { get; } = new();
        public FakeClock Clock { get; } = new();
        public Warehouse Warehouse { get; } = new("DEMO-BRU", "[DEMO] Brussels Warehouse", "Brussels");
        public Product Product { get; } = new("[DEMO] Office Chair", "DEMO-CHAIR");
        public StockCount Count { get; }
        public InventoryEntity Inventory { get; }
        public StockCountLine[] OriginalLines { get; }
        public AddStockCountLineCommand Command { get; }
        public AddStockCountLineCommandHandler Handler { get; }
        private readonly StockCountStatus _initialStatus;
        private readonly StockMovement[] _originalMovements;

        public Fixture(string? missing = null, StockCountStatus status = StockCountStatus.Draft,
            bool foreignWarehouse = false)
        {
            _initialStatus = status;
            User.Permissions.Add(StockFlowPolicies.StockCountsManage);
            Count = new StockCount(Warehouse.Id, Warehouse.Code, Warehouse.Name, "Cycle count",
                Clock.UtcNow.AddMinutes(-30), User.UserId!.Value);
            Count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "EXISTING", "Existing observation",
                10, 10, "earlier-version", Clock.UtcNow.AddMinutes(-20), Guid.NewGuid(), "Previously checked.");
            if (status != StockCountStatus.Draft)
            {
                Count.Submit(Clock.UtcNow.AddMinutes(-10), User.UserId.Value);
                if (status == StockCountStatus.Rejected)
                    Count.Reject(Clock.UtcNow.AddMinutes(-5), Guid.NewGuid(), "Recount required.");
                else if (status is StockCountStatus.Approved or StockCountStatus.Applied)
                    Count.Approve(Clock.UtcNow.AddMinutes(-5), Guid.NewGuid(), "Reviewed.");
                if (status == StockCountStatus.Applied)
                    Count.MarkApplied(Clock.UtcNow, Guid.NewGuid());
            }
            OriginalLines = Count.Lines.ToArray();
            var version = Guid.NewGuid();
            if (missing != "Stock count") Counts.AddTracked(Count, version);
            Inventory = new InventoryEntity(Product.Id, foreignWarehouse ? Guid.NewGuid() : Warehouse.Id);
            Inventory.ReceiveStock(100, "Existing receipt", Clock.UtcNow.AddHours(-1));
            Inventory.ReserveStock(30);
            _originalMovements = Inventory.PendingMovements.ToArray();
            if (missing != "Inventory") Inventories.Add(Inventory, "123");
            if (missing != "Product") Products.Add(Product);
            if (missing != "Warehouse") Warehouses.Add(Warehouse);
            Command = new AddStockCountLineCommand(Count.Id, version, Inventory.Id, "123", 97, "Shelf checked.");
            Handler = new AddStockCountLineCommandHandler(User, Counts, Inventories, Products, Warehouses, Clock);
        }

        public void AssertInventoryUnchanged()
        {
            Assert.Equal(100, Inventory.QuantityOnHand);
            Assert.Equal(30, Inventory.QuantityReserved);
            Assert.Equal(70, Inventory.QuantityAvailable);
            Assert.Equal(_originalMovements, Inventory.PendingMovements.ToArray());
            Assert.Equal(0, Inventories.SaveCallCount);
        }

        public void AssertUnchanged()
        {
            Assert.Equal(_initialStatus, Count.Status);
            Assert.Equal(OriginalLines, Count.Lines.ToArray());
            Assert.Equal(0, Counts.SaveCallCount);
            Assert.Empty(Counts.SavedCounts);
            AssertInventoryUnchanged();
        }

        public void AssertNoReadsOrWrites()
        {
            Assert.Equal(0, Counts.GetCallCount);
            Assert.Equal(0, Inventories.GetCallCount);
            Assert.Equal(0, Products.GetByIdCallCount);
            Assert.Equal(0, Warehouses.GetByIdCallCount);
            AssertUnchanged();
        }
    }
}
