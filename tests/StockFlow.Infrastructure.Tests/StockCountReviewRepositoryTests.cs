using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;

namespace StockFlow.Infrastructure.Tests;

// Save interception tests tracking and coordination without connecting to PostgreSQL.
public sealed class StockCountReviewRepositoryTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Review_PersistsDecisionAndVersionWithoutInventoryChanges(bool approve, bool autoDetect)
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareSubmitted(context, save, count);
        var originalVersion = context.Entry(count).Property<Guid>("Version").OriginalValue;
        var reviewer = Guid.NewGuid();
        var reviewedAt = count.CreatedAt.AddMinutes(3);
        Review(count, approve, reviewedAt, reviewer);
        context.ChangeTracker.AutoDetectChangesEnabled = autoDetect;
        using var cancellation = new CancellationTokenSource();
        save.Inspect = db =>
        {
            var header = db.Entry(count);
            Assert.Equal(EntityState.Modified, header.State);
            Assert.Equal(StockCountStatus.Submitted, header.Property(x => x.Status).OriginalValue);
            Assert.Equal(approve ? StockCountStatus.Approved : StockCountStatus.Rejected,
                header.Property(x => x.Status).CurrentValue);
            var version = header.Property<Guid>("Version");
            Assert.Equal(originalVersion, version.OriginalValue);
            Assert.NotEqual(originalVersion, version.CurrentValue);
            Assert.NotEqual(Guid.Empty, version.CurrentValue);
            Assert.True(version.IsModified);
            Assert.Equal(reviewedAt, count.ReviewedAt);
            Assert.Equal(reviewer, count.ReviewedByUserId);
            Assert.Equal("Review reason", count.ReviewReason);
            Assert.All(db.ChangeTracker.Entries<StockCountLine>(),
                line => Assert.Equal(EntityState.Unchanged, line.State));
            Assert.DoesNotContain(db.ChangeTracker.Entries(),
                entry => entry.Entity is StockFlow.Domain.Entities.Inventory or StockMovement);
        };

        await repository.SaveReviewAsync(count, cancellation.Token);

        Assert.Equal(1, save.Calls);
        Assert.Equal(cancellation.Token, save.Token);
        Assert.Equal(autoDetect, context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Review_FailedSaveBlocksScopeReuse(bool approve, bool concurrency)
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareSubmitted(context, save, count);
        Review(count, approve, count.CreatedAt.AddMinutes(3), Guid.NewGuid());
        var failure = concurrency
            ? (Exception)new DbUpdateConcurrencyException("Stale review")
            : new InvalidOperationException("Simulated persistence failure");
        save.Failure = failure;

        if (concurrency)
        {
            var conflict = await Assert.ThrowsAsync<StockCountConflictException>(
                () => repository.SaveReviewAsync(count));
            Assert.Equal(count.Id, conflict.StockCountId);
        }
        else
        {
            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(
                () => repository.SaveReviewAsync(count)));
        }

        var retry = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.SaveReviewAsync(count));
        Assert.Contains("Discard this scope", retry.Message);
        var lookup = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.GetByIdAsync(count.Id));
        Assert.Contains("Discard this scope", lookup.Message);
        Assert.Equal(1, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Review_CancellationDoesNotAdvanceVersion(bool approve)
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = await PrepareSubmitted(context, save, count);
        var version = context.Entry(count).Property<Guid>("Version").CurrentValue;
        Review(count, approve, count.CreatedAt.AddMinutes(3), Guid.NewGuid());
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repository.SaveReviewAsync(count, cancellation.Token));

        Assert.Equal(0, save.Calls);
        Assert.Equal(version, context.Entry(count).Property<Guid>("Version").CurrentValue);
    }

    [Theory]
    [InlineData("submitted")]
    [InlineData("detached")]
    [InlineData("attachedWithoutLoad")]
    [InlineData("originalDraft")]
    [InlineData("alreadyReviewed")]
    public async Task Review_RejectsInvalidTrackingOrTransition(string invalid)
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = new StockCountRepository(context);
        if (invalid is "submitted" or "originalDraft" or "alreadyReviewed")
            repository = await PrepareSubmitted(context, save, count);
        else
            count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        if (invalid != "submitted")
            Review(count, true, count.CreatedAt.AddMinutes(3), Guid.NewGuid());
        if (invalid == "attachedWithoutLoad")
        {
            context.Attach(count);
            context.Entry(count).Property(x => x.Status).OriginalValue = StockCountStatus.Submitted;
        }
        if (invalid == "originalDraft")
            context.Entry(count).Property(x => x.Status).OriginalValue = StockCountStatus.Draft;
        if (invalid == "alreadyReviewed")
        {
            context.ChangeTracker.DetectChanges();
            context.ChangeTracker.AcceptAllChanges();
        }

        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.SaveReviewAsync(count));

        Assert.Equal(0, save.Calls);
        Assert.True(context.ChangeTracker.AutoDetectChangesEnabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Review_RejectsObservationsNotIncludedInSavedSubmission(bool approve)
    {
        var count = CreateCount();
        var save = new InspectSave();
        await using var context = CreateContext(save);
        var repository = new StockCountRepository(context);
        await repository.SaveDraftAsync(count);
        context.ChangeTracker.AcceptAllChanges();
        count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "OTHER", "Other product", 5, 5,
            "124", count.CreatedAt.AddMinutes(1), Guid.NewGuid(), "Unsaved observation");
        count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        // Simulate inconsistent tracked state while retaining the repository's original lines.
        context.ChangeTracker.DetectChanges();
        context.ChangeTracker.AcceptAllChanges();
        save.Calls = 0;
        Review(count, approve, count.CreatedAt.AddMinutes(3), Guid.NewGuid());

        var failure = await Assert.ThrowsAsync<InvalidOperationException>(
            () => repository.SaveReviewAsync(count));

        Assert.Contains("Observation lines cannot change", failure.Message);
        Assert.Equal(0, save.Calls);
    }

    private static async Task<StockCountRepository> PrepareSubmitted(
        StockFlowDbContext context, InspectSave save, StockCount count)
    {
        var repository = new StockCountRepository(context);
        await repository.SaveDraftAsync(count);
        // Suppressed saves require explicit acceptance of EF tracking changes.
        context.ChangeTracker.AcceptAllChanges();
        count.Submit(count.CreatedAt.AddMinutes(2), Guid.NewGuid());
        await repository.SaveSubmissionAsync(count);
        context.ChangeTracker.AcceptAllChanges();
        save.Calls = 0;
        return repository;
    }

    private static StockCount CreateCount()
    {
        var count = new StockCount(Guid.NewGuid(), "BRU", "Brussels", "Physical count",
            new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), Guid.NewGuid());
        count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "TEST", "Product", 10, 8,
            "123", count.CreatedAt.AddMinutes(1), Guid.NewGuid(), "Physical observation");
        return count;
    }

    private static void Review(StockCount count, bool approve, DateTimeOffset time, Guid reviewer)
    {
        if (approve)
            count.Approve(time, reviewer, "Review reason");
        else
            count.Reject(time, reviewer, "Review reason");
    }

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
