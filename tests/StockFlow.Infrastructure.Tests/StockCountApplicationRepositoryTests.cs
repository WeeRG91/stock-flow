using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Infrastructure.Tests;

// Intercepted saves verify EF staging, not PostgreSQL transactions or concurrency execution.
public sealed class StockCountApplicationRepositoryTests
{
    [Theory]
    [InlineData(-2)]
    [InlineData(3)]
    [InlineData(0)]
    public async Task Application_StagesBalanceAndAttributedMovementThenAcknowledges(int variance)
    {
        await using var fixture = await Fixture.Create(variance);
        fixture.Apply();
        var oldVersion = fixture.Context.Entry(fixture.Count).Property<Guid>("Version").OriginalValue;
        using var cancellation = new CancellationTokenSource();
        fixture.Save.Inspect = context =>
        {
            var root = context.Entry(fixture.Count);
            Assert.Equal(StockCountStatus.Approved, root.Property(x => x.Status).OriginalValue);
            Assert.Equal(StockCountStatus.Applied, root.Property(x => x.Status).CurrentValue);
            Assert.Equal(oldVersion, root.Property<Guid>("Version").OriginalValue);
            Assert.NotEqual(oldVersion, root.Property<Guid>("Version").CurrentValue);
            Assert.True(root.Property<Guid>("Version").IsModified);
            Assert.NotNull(fixture.Count.AppliedAt);
            Assert.NotNull(fixture.Count.AppliedByUserId);
            var balance = context.Entry(fixture.Inventories[0]);
            Assert.True(balance.Property(x => x.QuantityOnHand).IsModified);
            Assert.Equal(123u, balance.Property<uint>("Version").OriginalValue);
            Assert.True(balance.Property<uint>("Version").Metadata.IsConcurrencyToken);
            Assert.Equal(10, balance.Property(x => x.QuantityOnHand).OriginalValue);
            Assert.Equal(10 + variance, balance.Property(x => x.QuantityOnHand).CurrentValue);
            Assert.False(balance.Property(x => x.QuantityReserved).IsModified);
            Assert.Equal(2, balance.Property(x => x.QuantityReserved).CurrentValue);
            Assert.All(context.ChangeTracker.Entries<StockCountLine>(),
                entry => Assert.Equal(EntityState.Unchanged, entry.State));
            var movements = context.ChangeTracker.Entries<StockMovement>().ToArray();
            Assert.Equal(variance == 0 ? 0 : 1, movements.Length);
            if (variance != 0)
            {
                var movement = Assert.Single(movements);
                Assert.Equal(EntityState.Added, movement.State);
                Assert.Equal(variance, movement.Entity.QuantityChange);
                Assert.Equal(fixture.Count.Id, movement.Entity.StockCountId);
                Assert.Equal(fixture.Count.Lines[0].Id, movement.Entity.StockCountLineId);
                Assert.Single(fixture.Inventories[0].PendingMovements);
            }
        };

        await fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories, cancellation.Token);

        Assert.Equal(1, fixture.Save.Calls);
        Assert.Equal(cancellation.Token, fixture.Save.Token);
        Assert.Empty(fixture.Inventories[0].PendingMovements);
    }

    [Fact]
    public async Task Application_MixedLinesIncludesZeroVarianceInSameSave()
    {
        await using var fixture = await Fixture.Create(-2, 0, 3);
        fixture.Apply();
        fixture.Context.ChangeTracker.AutoDetectChangesEnabled = false;
        fixture.Save.Inspect = context =>
        {
            Assert.Equal(3, context.ChangeTracker.Entries<InventoryEntity>()
                .Count(entry => entry.Property(x => x.QuantityOnHand).IsModified));
            Assert.Equal(2, context.ChangeTracker.Entries<StockMovement>().Count());
            Assert.Equal(2, fixture.Inventories.Sum(inventory => inventory.PendingMovements.Count));
        };

        await fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories);

        Assert.Equal(1, fixture.Save.Calls);
        Assert.All(fixture.Inventories, inventory => Assert.Empty(inventory.PendingMovements));
        Assert.False(fixture.Context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData("concurrency")]
    [InlineData("duplicateAdjustment")]
    [InlineData("otherUnique")]
    [InlineData("checkConstraint")]
    [InlineData("unexpected")]
    public async Task Application_FailedSaveDoesNotAcknowledgeAndBlocksScopeReuse(string kind)
    {
        await using var fixture = await Fixture.Create(-2, 0, 3);
        fixture.Apply();
        var pendingIds = fixture.Inventories.SelectMany(x => x.PendingMovements).Select(x => x.Id).ToArray();
        var failure = kind switch
        {
            "concurrency" => (Exception)new DbUpdateConcurrencyException("Stale balance"),
            "duplicateAdjustment" => DatabaseFailure(PostgresErrorCodes.UniqueViolation, "IX_StockMovements_StockCountLineId"),
            "otherUnique" => DatabaseFailure(PostgresErrorCodes.UniqueViolation, "UnrelatedIndex"),
            "checkConstraint" => DatabaseFailure(PostgresErrorCodes.CheckViolation, "UnrelatedCheck"),
            _ => new InvalidOperationException("Simulated save failure")
        };
        fixture.Save.Failure = failure;

        if (kind is "concurrency" or "duplicateAdjustment")
        {
            var conflict = await Assert.ThrowsAsync<StockCountConflictException>(() =>
                fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories));
            Assert.Equal(fixture.Count.Id, conflict.StockCountId);
        }
        else
        {
            var actual = await Record.ExceptionAsync(() =>
                fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories));
            Assert.Same(failure, actual);
        }

        Assert.Equal(pendingIds, fixture.Inventories.SelectMany(x => x.PendingMovements).Select(x => x.Id));
        var retry = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories));
        Assert.Contains("Discard this scope", retry.Message);
        var lookup = await Assert.ThrowsAsync<InvalidOperationException>(() => fixture.Repository.GetByIdAsync(fixture.Count.Id));
        Assert.Contains("Discard this scope", lookup.Message);
        Assert.Equal(1, fixture.Save.Calls);
        Assert.True(fixture.Context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("wrongBalance")]
    [InlineData("detached")]
    [InlineData("staleVersion")]
    [InlineData("staleQuantity")]
    [InlineData("changedReservations")]
    [InlineData("wrongFinalQuantity")]
    [InlineData("missingMovement")]
    [InlineData("wrongAttribution")]
    [InlineData("wrongTimestamp")]
    [InlineData("alreadyTrackedMovement")]
    public async Task Application_InvalidLastBalanceDoesNotStageAnyMovementsOrSave(string invalid)
    {
        await using var fixture = await Fixture.Create(-2, -2);
        fixture.Apply(invalid);
        var balances = fixture.Inventories.ToArray();
        var last = balances[1];
        switch (invalid)
        {
            case "missing": balances = [balances[0]]; break;
            case "duplicate": balances[1] = balances[0]; break;
            case "wrongBalance": balances[1] = new InventoryEntity(Guid.NewGuid(), fixture.Count.WarehouseId); break;
            case "detached": fixture.Context.Entry(last).State = EntityState.Detached; break;
            case "staleVersion": fixture.Context.Entry(last).Property<uint>("Version").OriginalValue = 999; break;
            case "staleQuantity": fixture.Context.Entry(last).Property(x => x.QuantityOnHand).OriginalValue = 11; break;
            case "changedReservations": last.ReserveStock(1); break;
            case "wrongFinalQuantity": last.ReceiveStock(1, "Unexpected receipt", fixture.Count.AppliedAt!.Value); break;
            case "missingMovement": last.AcknowledgePersistedMovements(last.PendingMovements.Select(x => x.Id).ToArray()); break;
            case "alreadyTrackedMovement": fixture.Context.StockMovements.Add(last.PendingMovements.Single()); break;
        }
        var version = fixture.Context.Entry(fixture.Count).Property<Guid>("Version").CurrentValue;
        var pendingIds = fixture.Inventories.SelectMany(x => x.PendingMovements).Select(x => x.Id).ToArray();

        var failure = await Record.ExceptionAsync(() => fixture.Repository.SaveApplicationAsync(fixture.Count, balances));

        Assert.NotNull(failure);
        Assert.True(failure is InvalidOperationException or StockCountConflictException);
        Assert.Equal(0, fixture.Save.Calls);
        Assert.Equal(version, fixture.Context.Entry(fixture.Count).Property<Guid>("Version").CurrentValue);
        Assert.Equal(pendingIds, fixture.Inventories.SelectMany(x => x.PendingMovements).Select(x => x.Id));
        Assert.Equal(invalid == "alreadyTrackedMovement" ? 1 : 0,
            fixture.Context.ChangeTracker.Entries<StockMovement>().Count());
        Assert.True(fixture.Context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Fact]
    public async Task Application_ZeroVarianceRejectsUnexpectedPendingMovements()
    {
        await using var fixture = await Fixture.Create(0);
        fixture.Apply();
        var inventory = fixture.Inventories[0];
        inventory.ReceiveStock(1, "Unexpected receipt", fixture.Count.AppliedAt!.Value);
        inventory.RemoveStock(1, "Unexpected removal", fixture.Count.AppliedAt.Value);

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories));

        Assert.Contains("unchanged balance", failure.Message);
        Assert.Equal(0, fixture.Save.Calls);
        Assert.Equal(2, inventory.PendingMovements.Count);
    }

    [Fact]
    public async Task Application_CancellationDoesNotStageOrAcknowledge()
    {
        await using var fixture = await Fixture.Create(-2);
        fixture.Apply();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories, cancellation.Token));

        Assert.Equal(0, fixture.Save.Calls);
        Assert.Single(fixture.Inventories[0].PendingMovements);
        Assert.Empty(fixture.Context.ChangeTracker.Entries<StockMovement>());
    }

    [Fact]
    public async Task Application_SecondSaveCannotInsertDuplicateMovements()
    {
        await using var fixture = await Fixture.Create(-2);
        fixture.Apply();
        await fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories);
        fixture.Context.ChangeTracker.AcceptAllChanges();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            fixture.Repository.SaveApplicationAsync(fixture.Count, fixture.Inventories));

        Assert.Equal(1, fixture.Save.Calls);
        Assert.Single(fixture.Context.ChangeTracker.Entries<StockMovement>());
        Assert.Empty(fixture.Inventories[0].PendingMovements);
    }

    private static DbUpdateException DatabaseFailure(string code, string constraint) => new(
        "Simulated database error", new PostgresException("Simulated", "ERROR", "ERROR", code,
            constraintName: constraint));

    private sealed class Fixture : IAsyncDisposable
    {
        public required StockFlowDbContext Context { get; init; }
        public required StockCountRepository Repository { get; init; }
        public required StockCount Count { get; init; }
        public required InventoryEntity[] Inventories { get; init; }
        public required InspectSave Save { get; init; }

        public static async Task<Fixture> Create(params int[] variances)
        {
            var save = new InspectSave();
            var context = new StockFlowDbContext(new DbContextOptionsBuilder<StockFlowDbContext>()
                .UseNpgsql("Host=localhost;Database=unused_stock_count_test").AddInterceptors(save).Options);
            var count = new StockCount(Guid.NewGuid(), "BRU", "Brussels", "Physical count",
                new DateTimeOffset(2026, 12, 4, 10, 0, 0, TimeSpan.Zero), Guid.NewGuid());
            var inventories = variances.Select(variance =>
            {
                var inventory = new InventoryEntity(Guid.NewGuid(), count.WarehouseId);
                inventory.ReceiveStock(10, "Initial stock", count.CreatedAt);
                inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(x => x.Id).ToArray());
                inventory.ReserveStock(2);
                count.AddLine(inventory.Id, inventory.ProductId, "TEST", "Product", 10, 10 + variance,
                    123u.ToString(CultureInfo.InvariantCulture), count.CreatedAt.AddMinutes(1), Guid.NewGuid(), "Counted");
                return inventory;
            }).ToArray();
            var repository = new StockCountRepository(context);
            await repository.SaveDraftAsync(count);
            context.ChangeTracker.AcceptAllChanges();
            count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
            await repository.SaveSubmissionAsync(count);
            context.ChangeTracker.AcceptAllChanges();
            count.Approve(count.CreatedAt.AddMinutes(3), Guid.NewGuid(), "Independent review");
            await repository.SaveReviewAsync(count);
            context.ChangeTracker.AcceptAllChanges();
            foreach (var inventory in inventories)
            {
                var entry = context.Attach(inventory);
                entry.Property<uint>("Version").CurrentValue = 123;
                entry.Property<uint>("Version").OriginalValue = 123;
                entry.Property<uint>("Version").IsModified = false;
            }
            save.Calls = 0;
            return new Fixture { Context = context, Repository = repository, Count = count,
                Inventories = inventories, Save = save };
        }

        public void Apply(string? invalid = null)
        {
            var time = Count.CreatedAt.AddMinutes(4);
            Count.MarkApplied(time, Guid.NewGuid());
            for (var index = 0; index < Inventories.Length; index++)
            {
                var line = Count.Lines[index];
                if (line.Variance == 0) continue;
                Inventories[index].AdjustStock(line.Variance, "Physical adjustment",
                    invalid == "wrongTimestamp" && index == 1 ? time.AddSeconds(1) : time,
                    invalid == "wrongAttribution" && index == 1 ? Guid.NewGuid() : Count.Id, line.Id);
            }
        }

        public ValueTask DisposeAsync() => Context.DisposeAsync();
    }

    private sealed class InspectSave : SaveChangesInterceptor
    {
        public int Calls { get; set; }
        public CancellationToken Token { get; private set; }
        public Action<StockFlowDbContext>? Inspect { get; set; }
        public Exception? Failure { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            Token = cancellationToken;
            if (Failure is not null) throw Failure;
            Inspect?.Invoke(Assert.IsType<StockFlowDbContext>(eventData.Context));
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }
}
