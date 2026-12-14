using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Infrastructure.Tests;

public sealed class InventoryVersionAccessTests
{
    [Fact]
    public async Task GetByIdWithVersion_WhenCancelled_DoesNotAttemptADatabaseConnection()
    {
        var connections = new RejectConnections();
        await using var context = CreateContext(connections);
        var repository = new InventoryRepository(context);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            repository.GetByIdWithVersionAsync(Guid.NewGuid(), cancellation.Token));

        Assert.Equal(0, connections.Attempts);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GetByIdWithVersion_AfterFailedSave_RejectsScopeReuseBeforeQuerying()
    {
        var connections = new RejectConnections();
        var saves = new FailSave();
        await using var context = CreateContext(connections, saves);
        var inventory = new InventoryEntity(Guid.NewGuid(), Guid.NewGuid());
        inventory.ReceiveStock(10, "Synthetic receipt",
            new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));
        var pending = inventory.PendingMovements.ToArray();
        var repository = new InventoryRepository(context);
        var saveFailure = await Assert.ThrowsAsync<InvalidOperationException>(() => repository.SaveAsync(inventory));
        Assert.Equal("Simulated save failure before database access.", saveFailure.Message);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            repository.GetByIdWithVersionAsync(inventory.Id));

        Assert.Contains("Discard this scope", error.Message);
        Assert.Equal(1, saves.CallCount);
        Assert.Equal(0, connections.Attempts);
        Assert.Equal(pending, inventory.PendingMovements.ToArray());
        Assert.Equal(10, inventory.QuantityOnHand);
    }

    private static StockFlowDbContext CreateContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_version_access_test")
            .AddInterceptors(interceptors)
            .Options);

    private sealed class RejectConnections : DbConnectionInterceptor
    {
        public int Attempts { get; private set; }

        public override InterceptionResult ConnectionOpening(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result)
        {
            Attempts++;
            throw new InvalidOperationException("Database access is forbidden in this unit test.");
        }

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            Attempts++;
            throw new InvalidOperationException("Database access is forbidden in this unit test.");
        }
    }

    private sealed class FailSave : SaveChangesInterceptor
    {
        public int CallCount { get; private set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            CallCount++;
            throw new InvalidOperationException("Simulated save failure before database access.");
        }
    }
}
