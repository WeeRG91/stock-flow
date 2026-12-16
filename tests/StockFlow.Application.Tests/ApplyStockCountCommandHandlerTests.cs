using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.ApplyStockCount;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests;

public sealed class ApplyStockCountCommandHandlerTests
{
    [Theory]
    [InlineData(105, 30)]
    [InlineData(97, 30)]
    [InlineData(100, 30)]
    [InlineData(0, 0)]
    [InlineData(30, 30)]
    [InlineData(int.MaxValue, 30)]
    public async Task Apply_UsesApprovedVarianceAndPreservesReservedStock(int counted, int reserved)
    {
        var f = new Fixture(counted: [counted], reserved: reserved);
        using var cancellation = new CancellationTokenSource();

        var result = await f.Handler.HandleAsync(f.Command, cancellation.Token);

        Assert.Equal(f.Count.Id, result.StockCountId);
        Assert.Equal(StockCountStatus.Applied, result.Status);
        Assert.Equal(f.Clock.UtcNow, result.AppliedAt);
        Assert.Equal(f.User.UserId, result.AppliedByUserId);
        Assert.Equal(StockCountStatus.Applied, f.Count.Status);
        Assert.Equal(result.AppliedAt, f.Count.AppliedAt);
        Assert.Equal(result.AppliedByUserId, f.Count.AppliedByUserId);
        var lineResult = Assert.Single(result.Lines);
        Assert.Equal(f.OriginalLines[0].Id, lineResult.StockCountLineId);
        Assert.Equal(f.Rows[0].Id, lineResult.InventoryId);
        Assert.Equal(counted - 100, lineResult.QuantityChange);
        Assert.Equal(counted, lineResult.QuantityOnHand);
        Assert.Equal(reserved, lineResult.QuantityReserved);
        Assert.Equal(counted - reserved, lineResult.QuantityAvailable);
        Assert.Equal(counted, f.Rows[0].QuantityOnHand);
        Assert.Equal(reserved, f.Rows[0].QuantityReserved);
        Assert.Empty(f.Rows[0].PendingMovements);
        Assert.Same(f.Rows[0], Assert.Single(f.Counts.LastApplicationInventories));
        if (counted == 100)
        {
            Assert.Null(lineResult.StockMovementId);
            Assert.Empty(f.Counts.LastApplicationMovements);
        }
        else
        {
            var movement = Assert.Single(f.Counts.LastApplicationMovements);
            Assert.Equal(movement.Id, lineResult.StockMovementId);
            AssertMovement(f, f.OriginalLines[0], f.Rows[0], movement);
        }
        Assert.Equal(cancellation.Token, f.Counts.ReceivedToken);
        Assert.Equal(cancellation.Token, f.Notifier.LastCancellationToken);
        f.AssertOneApplicationCommitAndNotification();
        f.AssertFrozenHistory();
    }

    [Fact]
    public async Task Apply_WithMixedVariances_PassesEveryInventoryAndOnlyNonzeroMovementsToOneSave()
    {
        var f = new Fixture();

        var result = await f.Handler.HandleAsync(f.Command);

        Assert.Equal(new[] { 105, 97, 100 }, f.Rows.Select(item => item.QuantityOnHand).ToArray());
        Assert.Equal(new[] { 5, -3, 0 }, result.Lines.Select(item => item.QuantityChange).ToArray());
        Assert.Equal(f.Rows.ToArray(), f.Counts.LastApplicationInventories.ToArray());
        Assert.Equal(2, f.Counts.LastApplicationMovements.Count);
        for (var i = 0; i < f.Rows.Count; i++)
        {
            var row = f.Rows[i];
            var line = f.OriginalLines[i];
            Assert.Equal(30, row.QuantityReserved);
            Assert.Empty(row.PendingMovements);
            if (line.Variance == 0)
                Assert.Null(result.Lines[i].StockMovementId);
            else
            {
                var movement = Assert.Single(f.Counts.LastApplicationMovements, item => item.InventoryId == row.Id);
                AssertMovement(f, line, row, movement);
                Assert.Equal(movement.Id, result.Lines[i].StockMovementId);
            }
        }
        f.AssertOneApplicationCommitAndNotification();
        f.AssertFrozenHistory();
    }

    [Fact]
    public async Task Apply_WithAllZeroVariances_CompletesAndIncludesAllInventoriesWithoutMovements()
    {
        var f = new Fixture(counted: [100, 100, 100]);

        var result = await f.Handler.HandleAsync(f.Command);

        Assert.Equal(StockCountStatus.Applied, result.Status);
        Assert.Equal(3, f.Counts.LastApplicationInventories.Count);
        Assert.Equal(f.User.UserId, result.AppliedByUserId);
        Assert.Equal(f.User.UserId, f.Count.AppliedByUserId);
        Assert.Equal(3, f.Inventories.GetCallCount);
        Assert.Empty(f.Counts.LastApplicationMovements);
        Assert.All(result.Lines, line =>
        {
            Assert.Equal(0, line.QuantityChange);
            Assert.Null(line.StockMovementId);
        });
        // Passing every row is coordination only; it does not prove xmin writes against PostgreSQL.
        f.AssertOriginalInventoryBalancesAndMovements();
        f.AssertOneApplicationCommitAndNotification();
        f.AssertFrozenHistory();
    }

    [Fact]
    public async Task Apply_WithNullCommand_DoesNotReadOrSave()
    {
        var f = new Fixture();
        await Assert.ThrowsAsync<ArgumentNullException>(() => f.Handler.HandleAsync(null!));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_WithoutValidIdentity_DoesNotReadOrSave(bool nullUser)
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
    [InlineData(StockFlowPolicies.StockCountsReview)]
    [InlineData(StockFlowPolicies.InventoryReceive)]
    public async Task Apply_WithoutApplyCapability_DoesNotReadOrSave(string? permission)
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
    public async Task Apply_WithoutAccess_RejectsBeforeRequestValidation(bool anonymous)
    {
        var f = new Fixture();
        f.User.Permissions.Clear();
        if (anonymous) f.User.UserId = null;
        var command = new ApplyStockCountCommand(Guid.Empty, Guid.Empty);
        if (anonymous)
            await Assert.ThrowsAsync<AuthenticationRequiredException>(() => f.Handler.HandleAsync(command));
        else
            await Assert.ThrowsAsync<PermissionDeniedException>(() => f.Handler.HandleAsync(command));
        f.AssertNoReadsOrWrites();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_WithEmptyIdentifier_RejectsBeforeLookup(bool countId)
    {
        var f = new Fixture();
        var command = countId ? f.Command with { StockCountId = Guid.Empty }
            : f.Command with { ExpectedVersion = Guid.Empty };
        var error = await Assert.ThrowsAsync<RequestValidationException>(() => f.Handler.HandleAsync(command));
        Assert.Equal(countId ? "StockCountId" : "ExpectedVersion", error.FieldName);
        f.AssertNoReadsOrWrites();
    }

    [Fact]
    public async Task Apply_WithMissingCount_DoesNotLoadInventoryOrSave()
    {
        var f = new Fixture(includeCount: false);
        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal("Stock count", error.ResourceName);
        Assert.Equal(f.Count.Id, error.ResourceId);
        Assert.Equal(0, f.Inventories.GetCallCount);
        Assert.Equal(0, f.Warehouses.GetByIdCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Apply_WithStaleCountVersion_RejectsBeforePreflight()
    {
        var f = new Fixture();
        var error = await Assert.ThrowsAsync<StockCountConflictException>(() =>
            f.Handler.HandleAsync(f.Command with { ExpectedVersion = Guid.NewGuid() }));
        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(0, f.Inventories.GetCallCount);
        Assert.Equal(0, f.Warehouses.GetByIdCallCount);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Apply_WhenNotApproved_PreservesOriginalState(StockCountStatus status)
    {
        var f = new Fixture(status: status);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal(0, f.Inventories.GetCallCount);
        Assert.Equal(0, f.Warehouses.GetByIdCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Apply_WithMissingWarehouse_DoesNotAdjustStock()
    {
        var f = new Fixture(issue: "missingWarehouse");
        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal("Warehouse", error.ResourceName);
        Assert.Equal(f.Warehouse.Id, error.ResourceId);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Apply_WithInactiveWarehouse_DoesNotAdjustStock()
    {
        var f = new Fixture();
        f.Warehouse.Deactivate();
        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Apply_WithMissingInventoryOnAnyLine_LeavesEveryBalanceUnchanged(int position)
    {
        var f = new Fixture(issue: "missingInventory", affectedPosition: position);
        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal("Inventory", error.ResourceName);
        Assert.Equal(f.Rows[position].Id, error.ResourceId);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Apply_WithMissingProductOnAnyLine_LeavesEveryBalanceUnchanged(int position)
    {
        var f = new Fixture(issue: "missingProduct", affectedPosition: position);
        var error = await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal("Product", error.ResourceName);
        Assert.Equal(f.Catalog[position].Id, error.ResourceId);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Apply_WithInactiveProductOnAnyLine_LeavesEveryBalanceUnchanged(int position)
    {
        var f = new Fixture();
        f.Catalog[position].Deactivate();
        await Assert.ThrowsAsync<BusinessRuleException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("warehouse")]
    [InlineData("product")]
    public async Task Apply_WithInventoryIdentityMismatch_DoesNotPartiallyApply(string issue)
    {
        var f = new Fixture(issue: issue, affectedPosition: 2);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Apply_WithStaleInventoryVersion_RejectsEvenWhenOnHandStillMatches(int position)
    {
        var f = new Fixture(issue: "version", affectedPosition: position);
        var error = await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal(f.Count.Id, error.StockCountId);
        Assert.Equal(100, f.Rows[position].QuantityOnHand);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Apply_WithMatchingTokenButDifferentCapturedQuantity_Rejects()
    {
        var f = new Fixture(issue: "quantity", affectedPosition: 2);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(" 123")]
    [InlineData("123 ")]
    [InlineData("0123")]
    public async Task Apply_WithNonidenticalSnapshotToken_DoesNotNormalizeIt(string token)
    {
        var f = new Fixture(issue: "tokenText", capturedToken: token);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal(token, f.OriginalLines[0].CapturedInventoryVersion);
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Apply_WithReservationConflictOnAnyLine_DoesNotPartiallyAdjustStock(int position)
    {
        var counted = new[] { 105, 97, 100 };
        counted[position] = 29;
        var f = new Fixture(counted: counted);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task Apply_WithUnrelatedPendingMovements_RejectsScopeWithoutAcknowledgingThem(int position)
    {
        var f = new Fixture(issue: "pending", affectedPosition: position);
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Single(f.Rows[position].PendingMovements);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Apply_WithStaleZeroVarianceLine_DoesNotSkipItsVersionCheck()
    {
        var f = new Fixture(counted: [100, 100, 100], issue: "version", affectedPosition: 2);
        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));
        Assert.Equal(3, f.Inventories.GetCallCount);
        f.AssertUnchanged();
    }

    [Fact]
    public async Task Apply_WhenAlreadyCancelled_DoesNotReadOrSave()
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
    [InlineData("beforeApproval")]
    public async Task Apply_WithInvalidServerClock_PreservesApprovalAndEveryInventory(string scenario)
    {
        var f = new Fixture();
        f.Clock.UtcNow = scenario switch
        {
            "default" => default,
            "positiveOffset" => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(2)),
            "negativeOffset" => f.Clock.UtcNow.ToOffset(TimeSpan.FromHours(-3)),
            _ => f.Count.ReviewedAt!.Value.AddTicks(-1)
        };
        await Assert.ThrowsAnyAsync<ArgumentException>(() => f.Handler.HandleAsync(f.Command));
        f.AssertUnchanged();
    }

    [Theory]
    [InlineData("conflict")]
    [InlineData("unexpected")]
    [InlineData("cancelled")]
    public async Task Apply_WhenSaveFails_PreservesPendingAdjustmentsAndDoesNotNotifyOrRetry(string scenario)
    {
        var f = new Fixture();
        Exception failure = scenario switch
        {
            "conflict" => new StockCountConflictException(f.Count.Id, "Simulated concurrent stock update"),
            "cancelled" => new OperationCanceledException("Simulated cancellation"),
            _ => new InvalidOperationException("Simulated persistence failure")
        };
        f.Counts.SaveException = failure;

        Assert.Same(failure, await Record.ExceptionAsync(() => f.Handler.HandleAsync(f.Command)));

        Assert.Equal(1, f.Counts.ApplicationSaveCallCount);
        Assert.Empty(f.Counts.SavedCounts);
        Assert.Empty(f.Counts.LastApplicationMovements);
        Assert.Empty(f.Notifier.Notifications);
        Assert.Equal(0, f.Inventories.SaveCallCount);
        Assert.Equal(0, f.Counts.SaveCallCount);
        Assert.Equal(0, f.Counts.SubmissionSaveCallCount);
        Assert.Equal(0, f.Counts.ReviewSaveCallCount);
        // Fake saves cannot roll back mutated aggregates. Discard this failed operation's scope.
        Assert.Equal(StockCountStatus.Applied, f.Count.Status);
        for (var i = 0; i < f.Rows.Count; i++)
        {
            Assert.Equal(f.OriginalLines[i].CountedQuantity, f.Rows[i].QuantityOnHand);
            if (f.OriginalLines[i].Variance == 0)
                Assert.Empty(f.Rows[i].PendingMovements);
            else
                AssertMovement(f, f.OriginalLines[i], f.Rows[i], Assert.Single(f.Rows[i].PendingMovements));
        }
        f.AssertFrozenHistory();
    }

    [Fact]
    public async Task Apply_WhenRepeated_DoesNotSaveAdjustmentsOrNotifyTwice()
    {
        var f = new Fixture();
        var first = await f.Handler.HandleAsync(f.Command);
        var balances = f.Rows.Select(item => item.QuantityOnHand).ToArray();
        var movementIds = f.Counts.LastApplicationMovements.Select(item => item.Id).ToArray();

        await Assert.ThrowsAsync<StockCountConflictException>(() => f.Handler.HandleAsync(f.Command));

        Assert.Equal(balances, f.Rows.Select(item => item.QuantityOnHand).ToArray());
        Assert.Equal(movementIds, f.Counts.LastApplicationMovements.Select(item => item.Id).ToArray());
        Assert.Equal(first.AppliedAt, f.Count.AppliedAt);
        Assert.Equal(first.AppliedByUserId, f.Count.AppliedByUserId);
        Assert.Equal(3, f.Inventories.GetCallCount);
        f.AssertOneApplicationCommitAndNotification();
    }

    [Theory]
    [InlineData("reviewer")]
    [InlineData("submitter")]
    [InlineData("counter")]
    public async Task Apply_WithApplyCapability_DoesNotRequireAnAdditionalIndependentApplier(string actor)
    {
        var f = new Fixture();
        f.User.UserId = actor switch
        {
            "reviewer" => f.Count.ReviewedByUserId,
            "submitter" => f.Count.SubmittedByUserId,
            _ => f.OriginalLines[0].CountedByUserId
        };

        var result = await f.Handler.HandleAsync(f.Command);

        Assert.Equal(f.User.UserId, result.AppliedByUserId);
        Assert.Equal(StockCountStatus.Applied, result.Status);
        Assert.All(f.Counts.LastApplicationMovements, movement =>
            Assert.Equal(f.User.UserId, movement.ActorUserId));
        f.AssertOneApplicationCommitAndNotification();
    }

    private static void AssertMovement(
        Fixture f, StockCountLine line, InventoryEntity inventory, StockMovement movement)
    {
        Assert.Equal(inventory.Id, movement.InventoryId);
        Assert.Equal(line.Variance, movement.QuantityChange);
        Assert.Equal(StockMovementType.Adjustment, movement.Type);
        Assert.Equal(f.Count.Id, movement.StockCountId);
        Assert.Equal(line.Id, movement.StockCountLineId);
        Assert.Equal(f.Count.AppliedAt, movement.OccurredAt);
        Assert.Equal(f.Count.AppliedByUserId, movement.ActorUserId);
        Assert.Equal(f.User.UserId, movement.ActorUserId);
        Assert.Contains(f.Count.Id.ToString(), movement.Reason);
        Assert.Contains(line.Id.ToString(), movement.Reason);
    }

    private sealed class Fixture
    {
        public FakeCurrentUser User { get; } = new() { UserId = Guid.NewGuid() };
        public FakeStockCountRepository Counts { get; } = new();
        public FakeInventoryRepository Inventories { get; } = new();
        public FakeProductRepository Products { get; } = new();
        public FakeWarehouseRepository Warehouses { get; } = new();
        public FakeInventoryChangeNotifier Notifier { get; } = new();
        public FakeClock Clock { get; } = new()
        {
            UtcNow = new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero)
        };
        public Warehouse Warehouse { get; } = new("DEMO-BRU", "Brussels Warehouse", "Brussels");
        public List<Product> Catalog { get; } = new();
        public List<InventoryEntity> Rows { get; } = new();
        public StockCount Count { get; }
        public StockCountLine[] OriginalLines { get; }
        public ApplyStockCountCommand Command { get; }
        public ApplyStockCountCommandHandler Handler { get; }
        private readonly StockCountStatus _initialStatus;
        private readonly int _reserved;
        private readonly List<StockMovement[]> _originalMovements = new();
        private readonly (DateTimeOffset? At, Guid? By, string? Reason) _review;
        private readonly (DateTimeOffset? At, Guid? By) _submission;
        private readonly (DateTimeOffset? At, Guid? By) _application;

        public Fixture(int[]? counted = null, int reserved = 30, bool includeCount = true,
            StockCountStatus status = StockCountStatus.Approved, string? issue = null,
            int affectedPosition = 0, string capturedToken = "123")
        {
            counted ??= [105, 97, 100];
            _reserved = reserved;
            _initialStatus = status;
            User.Permissions.Add(StockFlowPolicies.StockCountsApply);
            Count = new StockCount(Warehouse.Id, Warehouse.Code, Warehouse.Name, "Cycle count",
                Clock.UtcNow.AddMinutes(-30), Guid.NewGuid());
            if (issue != "missingWarehouse") Warehouses.Add(Warehouse);
            for (var i = 0; i < counted.Length; i++)
            {
                var affected = i == affectedPosition;
                var product = new Product($"Synthetic product {i}", $"DEMO-{i}");
                Catalog.Add(product);
                if (!(affected && issue == "missingProduct")) Products.Add(product);
                var inventory = new InventoryEntity(product.Id,
                    affected && issue == "warehouse" ? Guid.NewGuid() : Warehouse.Id);
                inventory.ReceiveStock(100, "Existing receipt", Clock.UtcNow.AddHours(-1));
                if (!(affected && issue == "pending"))
                    inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(item => item.Id).ToArray());
                if (reserved > 0) inventory.ReserveStock(reserved);
                Rows.Add(inventory);
                _originalMovements.Add(inventory.PendingMovements.ToArray());
                if (!(affected && issue == "missingInventory"))
                    Inventories.Add(inventory, affected && issue == "version" ? "changed-version" : "123");
                Count.AddLine(inventory.Id,
                    affected && issue == "product" ? Guid.NewGuid() : product.Id,
                    product.Sku, product.Name,
                    affected && issue == "quantity" ? 99 : 100, counted[i],
                    affected && issue == "tokenText" ? capturedToken : "123",
                    Clock.UtcNow.AddMinutes(-20 + i), Guid.NewGuid(), "Shelf checked.");
            }
            OriginalLines = Count.Lines.ToArray();
            if (status != StockCountStatus.Draft)
            {
                Count.Submit(Clock.UtcNow.AddMinutes(-5), Guid.NewGuid());
                if (status == StockCountStatus.Rejected)
                    Count.Reject(Clock.UtcNow.AddMinutes(-3), Guid.NewGuid(), "Original rejection.");
                else if (status is StockCountStatus.Approved or StockCountStatus.Applied)
                    Count.Approve(Clock.UtcNow.AddMinutes(-3), Guid.NewGuid(), "Original approval.");
                if (status == StockCountStatus.Applied)
                    Count.MarkApplied(Clock.UtcNow.AddMinutes(-1), Guid.NewGuid());
            }
            _review = (Count.ReviewedAt, Count.ReviewedByUserId, Count.ReviewReason);
            _submission = (Count.SubmittedAt, Count.SubmittedByUserId);
            _application = (Count.AppliedAt, Count.AppliedByUserId);
            var version = Guid.NewGuid();
            if (includeCount) Counts.AddTracked(Count, version);
            Command = new ApplyStockCountCommand(Count.Id, version);
            Handler = new ApplyStockCountCommandHandler(
                currentUser: User, stockCounts: Counts, inventories: Inventories,
                products: Products, warehouses: Warehouses, clock: Clock, notifier: Notifier);
            Notifier.OnNotify = _ =>
            {
                Assert.Equal(1, Counts.ApplicationSaveCallCount);
                Assert.Same(Count, Assert.Single(Counts.SavedCounts));
                Assert.Equal(StockCountStatus.Applied, Count.Status);
                Assert.All(Rows, row => Assert.Empty(row.PendingMovements));
            };
        }

        public void AssertFrozenHistory()
        {
            Assert.Equal(OriginalLines, Count.Lines.ToArray());
            Assert.Equal(_review, (Count.ReviewedAt, Count.ReviewedByUserId, Count.ReviewReason));
            Assert.Equal(_submission, (Count.SubmittedAt, Count.SubmittedByUserId));
        }

        public void AssertOriginalInventoryBalancesAndMovements()
        {
            for (var i = 0; i < Rows.Count; i++)
            {
                Assert.Equal(100, Rows[i].QuantityOnHand);
                Assert.Equal(_reserved, Rows[i].QuantityReserved);
                Assert.Equal(100 - _reserved, Rows[i].QuantityAvailable);
                Assert.Equal(_originalMovements[i], Rows[i].PendingMovements.ToArray());
            }
            Assert.Equal(0, Inventories.SaveCallCount);
        }

        public void AssertOneApplicationCommitAndNotification()
        {
            Assert.Equal(1, Counts.ApplicationSaveCallCount);
            Assert.Equal(0, Counts.SaveCallCount);
            Assert.Equal(0, Counts.SubmissionSaveCallCount);
            Assert.Equal(0, Counts.ReviewSaveCallCount);
            Assert.Equal(0, Inventories.SaveCallCount);
            Assert.Single(Notifier.Notifications);
        }

        public void AssertUnchanged()
        {
            Assert.Equal(_initialStatus, Count.Status);
            Assert.Equal(_application, (Count.AppliedAt, Count.AppliedByUserId));
            AssertFrozenHistory();
            AssertOriginalInventoryBalancesAndMovements();
            Assert.Equal(0, Counts.ApplicationSaveCallCount);
            Assert.Equal(0, Counts.SaveCallCount);
            Assert.Equal(0, Counts.SubmissionSaveCallCount);
            Assert.Equal(0, Counts.ReviewSaveCallCount);
            Assert.Empty(Counts.SavedCounts);
            Assert.Empty(Notifier.Notifications);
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
