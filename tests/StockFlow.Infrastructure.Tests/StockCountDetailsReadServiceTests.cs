using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.StockCounts;

namespace StockFlow.Infrastructure.Tests;

// Intercepts the real service's generated command; PostgreSQL is never contacted.
public sealed class StockCountDetailsReadServiceTests
{
    [Fact]
    public async Task Details_TranslatesHistoryObservationsAndMovementLookupInOneCommand()
    {
        var commands = new EmptyDetails();
        await using var context = CreateContext(commands);
        var countId = Guid.NewGuid();
        using var cancellation = new CancellationTokenSource();

        var result = await new StockCountReadService(context).GetByIdAsync(countId, cancellation.Token);

        Assert.Null(result); // The synthetic reader deliberately represents a missing count.
        Assert.Equal(1, commands.Calls);
        Assert.Equal(cancellation.Token, commands.Token);
        Assert.Contains(countId, commands.Parameters);
        var sql = Assert.IsType<string>(commands.Sql);
        Assert.Contains("\"StockCounts\"", sql);
        Assert.Contains("\"StockCountLines\"", sql);
        Assert.Contains("\"StockMovements\"", sql);
        foreach (var column in new[]
        {
            "SubmittedAt", "SubmittedByUserId", "ReviewedAt", "ReviewedByUserId",
            "ReviewReason", "AppliedAt", "AppliedByUserId", "Version",
            "CapturedQuantityOnHand", "CountedQuantity", "CapturedInventoryVersion",
            "CountedAt", "CountedByUserId", "Notes"
        })
            Assert.Contains($"\"{column}\"", sql);
        Assert.Contains("\"StockCountId\" =", sql);
        Assert.Contains("\"StockCountLineId\" =", sql);
        Assert.Contains("\"InventoryId\" =", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains("\"ProductSku\"", sql);
        Assert.DoesNotContain("JOIN \"Products\"", sql);
        Assert.DoesNotContain("JOIN \"Warehouses\"", sql);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Details_CancelledRequestDoesNotOpenAConnection()
    {
        var commands = new EmptyDetails();
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new StockCountReadService(context).GetByIdAsync(Guid.NewGuid(), cancellation.Token));

        Assert.Equal(0, commands.OpenAttempts);
        Assert.Equal(0, commands.Calls);
    }

    [Fact]
    public async Task Details_CommandFailureIsNotDisguisedAsMissingCount()
    {
        var failure = new InvalidOperationException("Simulated query failure");
        var commands = new EmptyDetails { Failure = failure };
        await using var context = CreateContext(commands);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new StockCountReadService(context).GetByIdAsync(Guid.NewGuid()));

        Assert.Same(failure, actual);
        Assert.Equal(1, commands.Calls);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    private static StockFlowDbContext CreateContext(EmptyDetails commands) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_stock_count_details_test")
            .AddInterceptors(new SuppressConnections(commands), commands).Options);

    private sealed class SuppressConnections(EmptyDetails commands) : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result,
            CancellationToken cancellationToken = default)
        {
            commands.OpenAttempts++;
            return ValueTask.FromResult(InterceptionResult.Suppress());
        }

        public override InterceptionResult ConnectionOpening(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result) =>
            throw new InvalidOperationException("Synchronous database access is forbidden.");
    }

    private sealed class EmptyDetails : DbCommandInterceptor
    {
        public int OpenAttempts { get; set; }
        public int Calls { get; private set; }
        public string? Sql { get; private set; }
        public object?[] Parameters { get; private set; } = [];
        public CancellationToken Token { get; private set; }
        public Exception? Failure { get; init; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            Sql = command.CommandText;
            Parameters = command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray();
            Token = cancellationToken;
            if (Failure is not null) throw Failure;
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(
                new DataTable().CreateDataReader()));
        }
    }
}
