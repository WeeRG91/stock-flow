using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;

namespace StockFlow.Infrastructure.Tests;

// Save interception verifies coordination and tracking, not database guarantees.
public sealed class StockCountDraftRepositoryTests
{
    [Fact]
    public async Task NewDraft_StagesHeaderAndLinesInOneSave()
    {
        var count = CreateCount();
        AddLine(count);
        AddLine(count);
        var save = new InspectSave();
        await using var context = CreateContext(save);
        save.Inspect = db =>
        {
            var header = Assert.Single(db.ChangeTracker.Entries<StockCount>());
            Assert.Equal(EntityState.Added, header.State);
            Assert.NotEqual(Guid.Empty, header.Property<Guid>("Version").CurrentValue);
            var lines = db.ChangeTracker.Entries<StockCountLine>().ToArray();
            Assert.Equal(2, lines.Length);
            Assert.All(lines, line =>
            {
                Assert.Equal(EntityState.Added, line.State);
                Assert.Equal(count.Id, line.Property<Guid>("StockCountId").CurrentValue);
            });
        };

        await new StockCountRepository(context).SaveDraftAsync(count);

        Assert.Equal(1, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Fact]
    public async Task ExistingDraft_StagesRemovalAndAdditionAndAdvancesParentVersion()
    {
        var count = CreateCount();
        AddLine(count);
        AddLine(count);
        var removed = count.Lines[0];
        var retained = count.Lines[1];
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = new StockCountRepository(context);
        await repository.SaveDraftAsync(count);
        // Suppressed saves do not accept changes; emulate that tracking step explicitly.
        context.ChangeTracker.AcceptAllChanges();
        var previousVersion = context.Entry(count).Property<Guid>("Version").OriginalValue;
        count.RemoveLine(removed.Id);
        AddLine(count);
        var added = count.Lines.Single(line => line.Id != retained.Id);
        save.Inspect = db =>
        {
            var header = db.Entry(count);
            Assert.Equal(EntityState.Modified, header.State);
            var version = header.Property<Guid>("Version");
            Assert.Equal(previousVersion, version.OriginalValue);
            Assert.NotEqual(previousVersion, version.CurrentValue);
            Assert.True(version.IsModified);
            Assert.Equal(EntityState.Deleted, db.Entry(removed).State);
            Assert.Equal(EntityState.Unchanged, db.Entry(retained).State);
            Assert.Equal(EntityState.Added, db.Entry(added).State);
            Assert.Equal(count.Id, db.Entry(added).Property<Guid>("StockCountId").CurrentValue);
        };

        await repository.SaveDraftAsync(count);

        Assert.Equal(2, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Fact]
    public async Task RepeatedSave_RefreshesLineSnapshotAfterSuccess()
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = new StockCountRepository(context);
        await repository.SaveDraftAsync(count);
        context.ChangeTracker.AcceptAllChanges();
        AddLine(count);
        await repository.SaveDraftAsync(count);
        context.ChangeTracker.AcceptAllChanges();
        var removed = Assert.Single(count.Lines);
        count.RemoveLine(removed.Id);
        save.Inspect = db => Assert.Equal(EntityState.Deleted, db.Entry(removed).State);

        await repository.SaveDraftAsync(count);

        Assert.Equal(3, save.Calls);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FailedSave_PreservesFailureMeaningAndPreventsScopeReuse(bool concurrency)
    {
        var count = CreateCount();
        AddLine(count);
        var failure = concurrency
            ? (Exception)new DbUpdateConcurrencyException("Simulated stale write")
            : new InvalidOperationException("Simulated persistence failure");
        var save = new InspectSave { Failure = failure };
        await using var context = CreateContext(save);
        var repository = new StockCountRepository(context);

        if (concurrency)
        {
            var conflict = await Assert.ThrowsAsync<StockCountConflictException>(
                () => repository.SaveDraftAsync(count));
            Assert.Equal(count.Id, conflict.StockCountId);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(
                () => repository.SaveDraftAsync(count)));
        }

        var retry = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.SaveDraftAsync(count));
        Assert.Contains("Discard this scope", retry.Message);
        var lookup = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.GetByIdAsync(count.Id));
        Assert.Contains("Discard this scope", lookup.Message);
        Assert.Equal(1, save.Calls);
        Assert.Single(count.Lines);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Fact]
    public async Task CancelledSave_DoesNotStageOrCommit()
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new StockCountRepository(context).SaveDraftAsync(count, cancellation.Token));

        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(0, save.Calls);
    }

    [Fact]
    public async Task SubmittedCount_IsRejectedWithoutStaging()
    {
        var count = CreateCount();
        AddLine(count);
        count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        var save = new InspectSave();
        await using var context = CreateContext(save);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new StockCountRepository(context).SaveDraftAsync(count));

        Assert.Empty(context.ChangeTracker.Entries());
        Assert.Equal(0, save.Calls);
    }

    [Fact]
    public async Task AttachedWithoutRepositoryLoad_IsRejectedAndRestoresDetection()
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        context.Attach(count);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new StockCountRepository(context).SaveDraftAsync(count));

        Assert.Contains("Load the stock count", exception.Message);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
        Assert.Equal(0, save.Calls);
    }

    private static StockCount CreateCount() => new(
        Guid.NewGuid(), "BRU", "Brussels", "Physical count",
        new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), Guid.NewGuid());

    private static void AddLine(StockCount count) => count.AddLine(
        Guid.NewGuid(), Guid.NewGuid(), "TEST-SKU", "Test product", 10, 8,
        "123", count.CreatedAt.AddMinutes(1), Guid.NewGuid(), "Physical observation");

    private static StockFlowDbContext CreateContext(InspectSave save) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_stock_count_test")
            .AddInterceptors(save).Options);

    private sealed class InspectSave : SaveChangesInterceptor
    {
        public int Calls { get; private set; }
        public Action<StockFlowDbContext>? Inspect { get; set; }
        public Exception? Failure { get; init; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            if (Failure is not null)
                throw Failure;
            Inspect?.Invoke(Assert.IsType<StockFlowDbContext>(eventData.Context));
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }
}
