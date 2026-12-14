using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Domain.Entities;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests.Fakes;

public sealed class FakeStockCountRepository : IStockCountRepository
{
    private readonly List<StockCount> _savedCounts = new();
    private readonly Dictionary<Guid, (StockCount Count, Guid Version)> _trackedCounts = new();

    public int GetCallCount { get; private set; }
    public Guid? ReceivedCountId { get; private set; }
    public int SaveCallCount { get; private set; }
    public int SubmissionSaveCallCount { get; private set; }
    public int ReviewSaveCallCount { get; private set; }
    public int ApplicationSaveCallCount { get; private set; }
    public IReadOnlyList<InventoryEntity> LastApplicationInventories { get; private set; } = [];
    public IReadOnlyList<StockMovement> LastApplicationMovements { get; private set; } = [];
    public CancellationToken ReceivedToken { get; private set; }
    public Exception? SaveException { get; set; }
    public IReadOnlyList<StockCount> SavedCounts => _savedCounts.AsReadOnly();

    public void AddTracked(StockCount stockCount, Guid version)
    {
        _trackedCounts.Add(stockCount.Id, (stockCount, version));
    }

    public Task<(StockCount Count, Guid Version)?> GetByIdAsync(
        Guid stockCountId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GetCallCount++;
        ReceivedCountId = stockCountId;
        ReceivedToken = cancellationToken;
        return Task.FromResult<(StockCount Count, Guid Version)?>(
            _trackedCounts.TryGetValue(stockCountId, out var tracked) ? tracked : null);
    }

    public Task SaveDraftAsync(StockCount stockCount, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SaveCallCount++;
        ReceivedToken = cancellationToken;

        if (SaveException is not null)
            return Task.FromException(SaveException);

        _savedCounts.Add(stockCount);
        _trackedCounts[stockCount.Id] = (stockCount, Guid.NewGuid());
        return Task.CompletedTask;
    }

    public Task SaveSubmissionAsync(StockCount stockCount, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        SubmissionSaveCallCount++;
        ReceivedToken = cancellationToken;

        if (SaveException is not null)
            return Task.FromException(SaveException);

        _savedCounts.Add(stockCount);
        _trackedCounts[stockCount.Id] = (stockCount, Guid.NewGuid());
        return Task.CompletedTask;
    }

    public Task SaveReviewAsync(StockCount stockCount, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ReviewSaveCallCount++;
        ReceivedToken = cancellationToken;

        if (SaveException is not null)
            return Task.FromException(SaveException);

        _savedCounts.Add(stockCount);
        _trackedCounts[stockCount.Id] = (stockCount, Guid.NewGuid());
        return Task.CompletedTask;
    }

    public Task SaveApplicationAsync(
        StockCount stockCount, IReadOnlyList<InventoryEntity> inventories,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ApplicationSaveCallCount++;
        ReceivedToken = cancellationToken;

        if (SaveException is not null)
            return Task.FromException(SaveException);

        LastApplicationInventories = inventories.ToArray();
        LastApplicationMovements = inventories.SelectMany(item => item.PendingMovements).ToArray();
        _savedCounts.Add(stockCount);
        _trackedCounts[stockCount.Id] = (stockCount, Guid.NewGuid());
        foreach (var inventory in inventories)
        {
            inventory.AcknowledgePersistedMovements(
                LastApplicationMovements.Where(item => item.InventoryId == inventory.Id)
                    .Select(item => item.Id).ToArray());
        }
        return Task.CompletedTask;
    }
}
