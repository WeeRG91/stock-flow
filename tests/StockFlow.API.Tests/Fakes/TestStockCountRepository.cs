using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Domain.Entities;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.API.Tests.Fakes;

public sealed class TestStockCountRepository : IStockCountRepository
{
    private readonly Dictionary<Guid, (StockCount Count, Guid Version)> _counts = new();
    public int GetCallCount { get; private set; }
    public int DraftSaveCallCount { get; private set; }
    public int SubmissionSaveCallCount { get; private set; }
    public int ReviewSaveCallCount { get; private set; }
    public int ApplicationSaveCallCount { get; private set; }
    public IReadOnlyList<InventoryEntity> AppliedInventories { get; private set; } = [];
    public IReadOnlyList<StockMovement> AppliedMovements { get; private set; } = [];
    public List<StockCount> SavedCounts { get; } = [];
    public Exception? SaveException { get; set; }
    public Exception? ReadException { get; set; }

    public void Add(StockCount count, Guid version) => _counts.Add(count.Id, (count, version));

    public Task<(StockCount Count, Guid Version)?> GetByIdAsync(Guid stockCountId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetCallCount++;
        if (ReadException is not null)
            return Task.FromException<(StockCount Count, Guid Version)?>(ReadException);
        return Task.FromResult<(StockCount Count, Guid Version)?>(
            _counts.TryGetValue(stockCountId, out var item) ? item : null);
    }

    public Task SaveDraftAsync(StockCount stockCount, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DraftSaveCallCount++;
        if (SaveException is not null) return Task.FromException(SaveException);
        SavedCounts.Add(stockCount);
        _counts[stockCount.Id] = (stockCount, Guid.NewGuid());
        return Task.CompletedTask;
    }

    public Task SaveSubmissionAsync(StockCount stockCount, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SubmissionSaveCallCount++;
        if (SaveException is not null) return Task.FromException(SaveException);
        SavedCounts.Add(stockCount);
        _counts[stockCount.Id] = (stockCount, Guid.NewGuid());
        return Task.CompletedTask;
    }

    public Task SaveReviewAsync(StockCount stockCount, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReviewSaveCallCount++;
        if (SaveException is not null) return Task.FromException(SaveException);
        SavedCounts.Add(stockCount);
        _counts[stockCount.Id] = (stockCount, Guid.NewGuid());
        return Task.CompletedTask;
    }

    public Task SaveApplicationAsync(StockCount stockCount, IReadOnlyList<InventoryEntity> inventories,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ApplicationSaveCallCount++;
        if (SaveException is not null) return Task.FromException(SaveException);
        AppliedInventories = inventories.ToArray();
        AppliedMovements = inventories.SelectMany(inventory => inventory.PendingMovements).ToArray();
        SavedCounts.Add(stockCount);
        _counts[stockCount.Id] = (stockCount, Guid.NewGuid());
        foreach (var inventory in inventories)
            inventory.AcknowledgePersistedMovements(AppliedMovements
                .Where(movement => movement.InventoryId == inventory.Id).Select(movement => movement.Id).ToArray());
        return Task.CompletedTask;
    }
}
