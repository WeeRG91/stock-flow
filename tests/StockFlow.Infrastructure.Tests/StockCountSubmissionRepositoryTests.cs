using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;

namespace StockFlow.Infrastructure.Tests;

// Saves are intercepted: these tests do not connect to PostgreSQL.
public sealed class StockCountSubmissionRepositoryTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Submission_UpdatesHeaderVersionAndHistoryWithoutChangingLines(bool autoDetect)
    {
        var count = CreateCount();
        AddLine(count);
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareDraft(context, save, count);
        var originalVersion = context.Entry(count).Property<Guid>("Version").OriginalValue;
        var actor = Guid.NewGuid();
        var submittedAt = count.CreatedAt.AddMinutes(2);
        count.Submit(submittedAt, actor);
        context.ChangeTracker.AutoDetectChangesEnabled = autoDetect;
        using var cancellation = new CancellationTokenSource();
        save.Inspect = db =>
        {
            var header = db.Entry(count);
            Assert.Equal(EntityState.Modified, header.State);
            var version = header.Property<Guid>("Version");
            Assert.Equal(originalVersion, version.OriginalValue);
            Assert.NotEqual(originalVersion, version.CurrentValue);
            Assert.NotEqual(Guid.Empty, version.CurrentValue);
            Assert.True(version.IsModified);
            Assert.Equal(StockCountStatus.Draft, header.Property(x => x.Status).OriginalValue);
            Assert.Equal(StockCountStatus.Submitted, header.Property(x => x.Status).CurrentValue);
            Assert.Equal(submittedAt, count.SubmittedAt);
            Assert.Equal(actor, count.SubmittedByUserId);
            Assert.All(db.ChangeTracker.Entries<StockCountLine>(),
                entry => Assert.Equal(EntityState.Unchanged, entry.State));
            Assert.Empty(db.ChangeTracker.Entries<StockMovement>());
        };

        await repository.SaveSubmissionAsync(count, cancellation.Token);

        Assert.Equal(1, save.Calls);
        Assert.Equal(cancellation.Token, save.Token);
        Assert.Equal(autoDetect, context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData("add")]
    [InlineData("remove")]
    [InlineData("replace")]
    public async Task Submission_RejectsUnsavedObservationChanges(string change)
    {
        var count = CreateCount();
        AddLine(count);
        AddLine(count);
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareDraft(context, save, count);
        if (change != "add")
            count.RemoveLine(count.Lines[0].Id);
        if (change != "remove")
            AddLine(count);
        count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.SaveSubmissionAsync(count));

        Assert.Contains("Save Draft observation changes", exception.Message);
        Assert.Equal(0, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Submission_FailedPersistenceBlocksFurtherUse(bool concurrency)
    {
        var count = CreateCount();
        AddLine(count);
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareDraft(context, save, count);
        count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        var failure = concurrency
            ? (Exception)new DbUpdateConcurrencyException("Stale count")
            : new InvalidOperationException("Simulated save failure");
        save.Failure = failure;

        if (concurrency)
        {
            var conflict = await Assert.ThrowsAsync<StockCountConflictException>(
                () => repository.SaveSubmissionAsync(count));
            Assert.Equal(count.Id, conflict.StockCountId);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(
                () => repository.SaveSubmissionAsync(count)));
        }

        var retry = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.SaveSubmissionAsync(count));
        Assert.Contains("Discard this scope", retry.Message);
        var lookup = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.GetByIdAsync(count.Id));
        Assert.Contains("Discard this scope", lookup.Message);
        Assert.Equal(1, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Fact]
    public async Task Submission_CancellationStopsBeforeSave()
    {
        var count = CreateCount();
        AddLine(count);
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareDraft(context, save, count);
        var version = context.Entry(count).Property<Guid>("Version").CurrentValue;
        count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repository.SaveSubmissionAsync(count, cancellation.Token));

        Assert.Equal(0, save.Calls);
        Assert.Equal(version, context.Entry(count).Property<Guid>("Version").CurrentValue);
    }

    [Theory]
    [InlineData("draft")]
    [InlineData("detached")]
    [InlineData("attachedWithoutLoad")]
    [InlineData("alreadySubmitted")]
    public async Task Submission_RejectsInvalidTrackingOrTransition(string invalid)
    {
        var count = CreateCount();
        AddLine(count);
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = new StockCountRepository(context);
        if (invalid is "draft" or "alreadySubmitted")
            repository = await PrepareDraft(context, save, count);
        if (invalid != "draft")
            count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        if (invalid == "attachedWithoutLoad")
        {
            context.Attach(count);
            context.Entry(count).Property(x => x.Status).OriginalValue = StockCountStatus.Draft;
        }
        if (invalid == "alreadySubmitted")
        {
            context.ChangeTracker.DetectChanges();
            context.ChangeTracker.AcceptAllChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.SaveSubmissionAsync(count));

        Assert.Equal(0, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    private static async Task<StockCountRepository> PrepareDraft(
        StockFlowDbContext context, InspectSave save, StockCount count)
    {
        var repository = new StockCountRepository(context);
        await repository.SaveDraftAsync(count);
        // A suppressed save does not perform EF's usual acceptance of tracking changes.
        context.ChangeTracker.AcceptAllChanges();
        save.Calls = 0;
        return repository;
    }

    private static StockCount CreateCount() => new(
        Guid.NewGuid(), "BRU", "Brussels", "Physical count",
        new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), Guid.NewGuid());

    private static void AddLine(StockCount count) => count.AddLine(
        Guid.NewGuid(), Guid.NewGuid(), "TEST", "Product", 10, 8, "123",
        count.CreatedAt.AddMinutes(1), Guid.NewGuid(), "Physical observation");

    private static StockFlowDbContext CreateContext(InspectSave save) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_stock_count_test")
            .AddInterceptors(save).Options);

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
            if (Failure is not null)
                throw Failure;
            Inspect?.Invoke(Assert.IsType<StockFlowDbContext>(eventData.Context));
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }
}
