using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Infrastructure.Inventory.Reconciliation;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Tests;

// Tests SQL translation and materialization with synthetic rows, without PostgreSQL execution.
public sealed class OutstandingTransferReadServiceTests
{
    [Fact]
    public async Task Page_TranslatesOutstandingPredicatesAndStablePaginationWithoutInventoryJoins()
    {
        var commands = new Commands();
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();

        await new OutstandingTransferReadService(context).GetPageAsync(2, 10, null, null, cancellation.Token);

        Assert.Equal(2, commands.Sql.Count);
        Assert.All(commands.Sql, sql =>
        {
            Assert.Contains("\"Transfers\"", sql);
            Assert.Contains("\"TransferLines\"", sql);
            Assert.Contains("\"Status\" IN (2, 3)", sql);
            Assert.Matches("\\.\"DispatchedQuantity\" > .*\\.\"ReceivedQuantity\"", sql);
            Assert.DoesNotContain("\"Inventories\"", sql);
            Assert.DoesNotContain("\"Products\"", sql);
            Assert.DoesNotContain("\"Warehouses\"", sql);
        });
        var page = commands.Sql[1];
        Assert.Matches("ORDER BY .*\\.\"DispatchedAt\" DESC, .*\\.\"Id\", .*\\.\"Id\"", page);
        Assert.Contains("LIMIT", page);
        Assert.Contains("OFFSET", page);
        Assert.All(commands.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Page_ParameterizesProductAndEitherEndWarehouseFilters(bool productFilter, bool warehouseFilter)
    {
        var commands = new Commands();
        await using var context = CreateContext(commands);
        Guid? product = productFilter ? Guid.NewGuid() : null;
        Guid? warehouse = warehouseFilter ? Guid.NewGuid() : null;

        await new OutstandingTransferReadService(context).GetPageAsync(1, 20, product, warehouse);

        for (var index = 0; index < 2; index++)
        {
            if (product.HasValue)
            {
                Assert.Contains("\"ProductId\" =", commands.Sql[index]);
                Assert.Contains(commands.Values[index], value => Equals(value, product.Value));
            }
            if (warehouse.HasValue)
            {
                Assert.Contains("\"SourceWarehouseId\" =", commands.Sql[index]);
                Assert.Contains("OR", commands.Sql[index]);
                Assert.Contains("\"DestinationWarehouseId\" =", commands.Sql[index]);
                Assert.Contains(commands.Values[index], value => Equals(value, warehouse.Value));
            }
        }
    }

    [Theory]
    [InlineData(10, 0, 10L)]
    [InlineData(10, 4, 6L)]
    [InlineData(int.MaxValue, 0, 2147483647L)]
    [InlineData(int.MaxValue, int.MaxValue - 1, 1L)]
    public async Task Page_ProjectsTransferSnapshotsAndOutstandingQuantity(int dispatched, int received, long expected)
    {
        var row = new Row(dispatched, received);
        var commands = new Commands();
        commands.Rows.Add(row);
        await using var context = CreateContext(commands);

        var result = await new OutstandingTransferReadService(context).GetPageAsync(1, 20, null, null);

        var item = Assert.Single(result.Items);
        Assert.Equal(row.TransferId, item.TransferId);
        Assert.Equal(row.LineId, item.TransferLineId);
        Assert.Equal(row.ProductId, item.ProductId);
        Assert.Equal("CHAIR-SNAPSHOT", item.ProductSku);
        Assert.Equal("Original chair name", item.ProductName);
        Assert.Equal(row.SourceId, item.SourceWarehouseId);
        Assert.Equal("BRU", item.SourceWarehouseCode);
        Assert.Equal("Original Brussels name", item.SourceWarehouseName);
        Assert.Equal(row.DestinationId, item.DestinationWarehouseId);
        Assert.Equal("LIE", item.DestinationWarehouseCode);
        Assert.Equal("Original Liege name", item.DestinationWarehouseName);
        Assert.Equal(dispatched, item.DispatchedQuantity);
        Assert.Equal(received, item.ReceivedQuantity);
        Assert.Equal(expected, item.InTransitQuantity);
        Assert.Equal(row.DispatchedAt, item.DispatchedAt);
        Assert.Equal(row.ActorId, item.DispatchedByUserId);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Page_PreservesNullableDispatchHistoryWithoutInventingValues(bool missingTimestamp)
    {
        var row = new Row(5, 2)
        {
            DispatchedAt = missingTimestamp ? null : new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero),
            ActorId = null
        };
        var commands = new Commands();
        commands.Rows.Add(row);
        await using var context = CreateContext(commands);
        var result = await new OutstandingTransferReadService(context).GetPageAsync(1, 20, null, null);
        var item = Assert.Single(result.Items);
        Assert.Equal(row.DispatchedAt, item.DispatchedAt);
        Assert.Null(item.DispatchedByUserId);
    }

    [Fact]
    public async Task Page_CountsLinesRatherThanTransfersOrUnits()
    {
        var commands = new Commands();
        var first = new Row(10, 2);
        commands.Rows.Add(first);
        commands.Rows.Add(new Row(5, 1) { TransferId = first.TransferId });
        await using var context = CreateContext(commands);

        var result = await new OutstandingTransferReadService(context).GetPageAsync(1, 20, null, null);

        Assert.Equal(2, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
        Assert.Single(result.Items.Select(item => item.TransferId).Distinct());
        Assert.Equal(2, result.Items.Select(item => item.TransferLineId).Distinct().Count());
        Assert.Equal(12L, result.Items.Sum(item => item.InTransitQuantity));
    }

    [Fact]
    public async Task Page_EmptyPageRetainsMetadata()
    {
        var commands = new Commands { CountResult = 7 };
        await using var context = CreateContext(commands);
        var result = await new OutstandingTransferReadService(context).GetPageAsync(9, 20, null, null);
        Assert.Empty(result.Items);
        Assert.Equal(7, result.TotalCount);
        Assert.Equal(9, result.PageNumber);
        Assert.Equal(20, result.PageSize);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Page_PropagatesCountOrResultsFailures(int failedCommand)
    {
        var commands = new Commands { FailedCommand = failedCommand };
        await using var context = CreateContext(commands);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new OutstandingTransferReadService(context).GetPageAsync(1, 20, null, null));
        Assert.Equal("Synthetic outstanding-transfer failure", error.Message);
    }

    [Fact]
    public async Task Page_CancelledRequestDoesNotOpenConnection()
    {
        var commands = new Commands();
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new OutstandingTransferReadService(context).GetPageAsync(1, 20, null, null, cancellation.Token));
        Assert.Equal(0, commands.OpenAttempts);
        Assert.Empty(commands.Sql);
    }

    [Fact]
    public void Constructor_RejectsMissingContext() =>
        Assert.Throws<ArgumentNullException>(() => new OutstandingTransferReadService(null!));

    private static StockFlowDbContext CreateContext(Commands commands) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_outstanding_transfer_test")
            .AddInterceptors(new SuppressConnections(commands), commands).Options);

    private sealed record Row(int Dispatched, int Received)
    {
        public Guid TransferId { get; init; } = Guid.NewGuid();
        public Guid LineId { get; } = Guid.NewGuid();
        public Guid ProductId { get; } = Guid.NewGuid();
        public Guid SourceId { get; } = Guid.NewGuid();
        public Guid DestinationId { get; } = Guid.NewGuid();
        public DateTimeOffset? DispatchedAt { get; init; } = new DateTimeOffset(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);
        public Guid? ActorId { get; init; } = Guid.NewGuid();
    }

    private sealed class SuppressConnections(Commands commands) : DbConnectionInterceptor
    {
        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection,
            ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default)
        {
            commands.OpenAttempts++;
            return ValueTask.FromResult(InterceptionResult.Suppress());
        }
    }

    private sealed class Commands : DbCommandInterceptor
    {
        public List<Row> Rows { get; } = [];
        public List<string> Sql { get; } = [];
        public List<object?[]> Values { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public int? CountResult { get; init; }
        public int FailedCommand { get; init; }
        public int OpenAttempts { get; set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Sql.Add(command.CommandText);
            Values.Add(command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray());
            Tokens.Add(cancellationToken);
            if (FailedCommand == Sql.Count) throw new InvalidOperationException("Synthetic outstanding-transfer failure");
            var table = new DataTable();
            if (Sql.Count == 1)
            {
                table.Columns.Add("Count", typeof(int));
                table.Rows.Add(CountResult ?? Rows.Count);
            }
            else
            {
                table.Columns.Add("TransferId", typeof(Guid));
                table.Columns.Add("TransferLineId", typeof(Guid));
                table.Columns.Add("ProductId", typeof(Guid));
                table.Columns.Add("ProductSku", typeof(string));
                table.Columns.Add("ProductName", typeof(string));
                table.Columns.Add("SourceWarehouseId", typeof(Guid));
                table.Columns.Add("SourceWarehouseCode", typeof(string));
                table.Columns.Add("SourceWarehouseName", typeof(string));
                table.Columns.Add("DestinationWarehouseId", typeof(Guid));
                table.Columns.Add("DestinationWarehouseCode", typeof(string));
                table.Columns.Add("DestinationWarehouseName", typeof(string));
                table.Columns.Add("DispatchedQuantity", typeof(int));
                table.Columns.Add("ReceivedQuantity", typeof(int));
                table.Columns.Add("DispatchedAt", typeof(DateTimeOffset));
                table.Columns.Add("DispatchedByUserId", typeof(Guid));
                foreach (var row in Rows)
                    table.Rows.Add(row.TransferId, row.LineId, row.ProductId, "CHAIR-SNAPSHOT", "Original chair name",
                        row.SourceId, "BRU", "Original Brussels name", row.DestinationId, "LIE", "Original Liege name",
                        row.Dispatched, row.Received, (object?)row.DispatchedAt ?? DBNull.Value,
                        (object?)row.ActorId ?? DBNull.Value);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
