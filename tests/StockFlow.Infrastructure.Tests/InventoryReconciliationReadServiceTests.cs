using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Infrastructure.Inventory.Reconciliation;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Tests;

// EF generates PostgreSQL SQL, but interceptors return synthetic rows.
// Neither database execution nor PostgreSQL snapshot isolation is verified here.
public sealed class InventoryReconciliationReadServiceTests
{
    [Fact]
    public async Task Page_CombinesBalanceAndAllAggregatesInOneBoundedResultsCommand()
    {
        var commands = new Commands();
        commands.Rows.Add(new Row(100, 10, 10, 3, 100));
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();

        var result = await new InventoryReconciliationReadService(context)
            .GetPageAsync(2, 20, null, null, cancellation.Token);

        Assert.Equal(2, commands.Sql.Count);
        Assert.DoesNotContain("StockReservations", commands.Sql[0]);
        Assert.DoesNotContain("StockMovements", commands.Sql[0]);
        var sql = commands.Sql[1];
        Assert.Contains("\"QuantityOnHand\"", sql);
        Assert.Contains("\"QuantityReserved\"", sql);
        Assert.Contains("\"StockReservations\"", sql);
        Assert.Contains("\"Status\" = 1", sql);
        Assert.Contains("\"StockMovements\"", sql);
        Assert.Contains("sum(", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("bigint", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("count(*)", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("COALESCE", sql);
        Assert.Contains("\"InventoryId\" =", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains("\"Name\"", sql);
        Assert.Contains("\"Id\"", sql);
        Assert.Contains("LIMIT", sql);
        Assert.Contains("OFFSET", sql);
        Assert.DoesNotContain("TransferLines", sql);
        Assert.DoesNotContain("OccurredAt", sql);
        Assert.All(commands.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(20, result.PageSize);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Page_UsesParameterizedCatalogFiltersInBothCommands(bool productFilter, bool warehouseFilter)
    {
        var commands = new Commands();
        await using var context = CreateContext(commands);
        Guid? product = productFilter ? Guid.NewGuid() : null;
        Guid? warehouse = warehouseFilter ? Guid.NewGuid() : null;

        await new InventoryReconciliationReadService(context).GetPageAsync(1, 20, product, warehouse);

        Assert.Equal(2, commands.Sql.Count);
        for (var index = 0; index < 2; index++)
        {
            if (product.HasValue)
            {
                Assert.Contains("\"ProductId\" =", commands.Sql[index]);
                Assert.Contains(commands.Values[index], value => Equals(value, product.Value));
            }
            if (warehouse.HasValue)
            {
                Assert.Contains("\"WarehouseId\" =", commands.Sql[index]);
                Assert.Contains(commands.Values[index], value => Equals(value, warehouse.Value));
            }
        }
    }

    [Theory]
    [InlineData(100, 10, 10L, 3L, 100L, ReconciliationStatus.Match)]
    [InlineData(100, 10, 8L, 3L, 100L, ReconciliationStatus.Mismatch)]
    [InlineData(100, 8, 10L, 3L, 90L, ReconciliationStatus.Mismatch)]
    [InlineData(0, 0, 0L, 0L, 0L, ReconciliationStatus.Match)]
    [InlineData(int.MaxValue, 0, 4000000000L, 5000000000L, -3000000000L, ReconciliationStatus.Mismatch)]
    public async Task Page_ProjectsLongAggregatesAndEvidenceStatuses(int onHand, int reserved, long active,
        long movementCount, long movementChange, ReconciliationStatus expected)
    {
        var row = new Row(onHand, reserved, active, movementCount, movementChange);
        var commands = new Commands();
        commands.Rows.Add(row);
        await using var context = CreateContext(commands);

        var result = await new InventoryReconciliationReadService(context).GetPageAsync(1, 20, null, null);

        var item = Assert.Single(result.Items);
        Assert.Equal(row.InventoryId, item.InventoryId);
        Assert.Equal(row.ProductId, item.ProductId);
        Assert.Equal(row.WarehouseId, item.WarehouseId);
        Assert.Equal("Chair", item.ProductName);
        Assert.Equal("CHAIR", item.Sku);
        Assert.Equal("Brussels", item.WarehouseName);
        Assert.Equal("BRU", item.WarehouseCode);
        Assert.Equal(onHand, item.QuantityOnHand);
        Assert.Equal(reserved, item.QuantityReserved);
        Assert.Equal((long)onHand - reserved, item.QuantityAvailable);
        Assert.Equal(active, item.ActiveReservationQuantity);
        Assert.Equal((long)reserved - active, item.ReservationDifference);
        Assert.Equal(expected, item.ReservationStatus);
        Assert.Equal(movementCount, item.RecordedMovementCount);
        Assert.Equal(movementChange, item.RecordedMovementQuantityChange);
        Assert.Equal(ReconciliationStatus.InsufficientEvidence, item.MovementHistoryStatus);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Page_EmptyPageKeepsPaginationMetadata()
    {
        var commands = new Commands { CountResult = 7 };
        await using var context = CreateContext(commands);

        var result = await new InventoryReconciliationReadService(context).GetPageAsync(9, 20, null, null);

        Assert.Empty(result.Items);
        Assert.Equal(7, result.TotalCount);
        Assert.Equal(9, result.PageNumber);
        Assert.Equal(2, commands.Sql.Count);
    }

    [Theory]
    [InlineData(6L, ReconciliationStatus.Match)]
    [InlineData(4L, ReconciliationStatus.Mismatch)]
    public async Task Page_SimulatedUpdateAfterCountUsesOnlyFinalResultsValuesForComparison(
        long activeAfterUpdate, ReconciliationStatus expected)
    {
        var commands = new Commands { CountResult = 1 };
        var earlier = new Row(100, 2, 2, 1, 100);
        commands.Rows.Add(earlier);
        commands.AfterCount = () =>
        {
            commands.Rows.Clear();
            commands.Rows.Add(earlier with { OnHand = 120, Reserved = 6, Active = activeAfterUpdate,
                MovementCount = 2, MovementChange = 120 });
            commands.Rows.Add(new Row(10, 0, 0, 1, 10));
        };
        await using var context = CreateContext(commands);

        var result = await new InventoryReconciliationReadService(context).GetPageAsync(1, 20, null, null);

        Assert.Equal(1, result.TotalCount);
        Assert.Equal(2, result.Items.Count);
        var item = result.Items[0];
        Assert.Equal(120, item.QuantityOnHand);
        Assert.Equal(6, item.QuantityReserved);
        Assert.Equal(activeAfterUpdate, item.ActiveReservationQuantity);
        Assert.Equal(expected, item.ReservationStatus);
        Assert.Equal(2, commands.Sql.Count);
        // Simulates changed command results only; it does not simulate or prove MVCC.
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Page_DoesNotSwallowCountOrResultsFailures(int failedCommand)
    {
        var commands = new Commands { FailedCommand = failedCommand };
        await using var context = CreateContext(commands);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new InventoryReconciliationReadService(context).GetPageAsync(1, 20, null, null));
        Assert.Equal("Synthetic command failure", error.Message);
        Assert.Equal(failedCommand, commands.Sql.Count);
    }

    [Fact]
    public async Task Page_PreCancelledRequestDoesNotOpenConnection()
    {
        var commands = new Commands();
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new InventoryReconciliationReadService(context)
            .GetPageAsync(1, 20, null, null, cancellation.Token));
        Assert.Empty(commands.Sql);
        Assert.Equal(0, commands.OpenAttempts);
    }

    [Fact]
    public void Constructor_RejectsMissingContext() =>
        Assert.Throws<ArgumentNullException>(() => new InventoryReconciliationReadService(null!));

    private static StockFlowDbContext CreateContext(Commands commands) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_reconciliation_read_test")
            .AddInterceptors(new SuppressConnections(commands), commands).Options);

    private sealed record Row(int OnHand, int Reserved, long Active, long MovementCount, long MovementChange)
    {
        public Guid InventoryId { get; init; } = Guid.NewGuid();
        public Guid ProductId { get; init; } = Guid.NewGuid();
        public Guid WarehouseId { get; init; } = Guid.NewGuid();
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
        public int? CountResult { get; init; }
        public int FailedCommand { get; init; }
        public Action? AfterCount { get; set; }
        public int OpenAttempts { get; set; }
        public List<string> Sql { get; } = [];
        public List<object?[]> Values { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Sql.Add(command.CommandText);
            Values.Add(command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray());
            Tokens.Add(cancellationToken);
            if (Sql.Count == FailedCommand) throw new InvalidOperationException("Synthetic command failure");
            var table = new DataTable();
            if (Sql.Count == 1)
            {
                table.Columns.Add("Count", typeof(int));
                table.Rows.Add(CountResult ?? Rows.Count);
                AfterCount?.Invoke();
            }
            else
            {
                table.Columns.Add("InventoryId", typeof(Guid));
                table.Columns.Add("ProductId", typeof(Guid));
                table.Columns.Add("ProductName", typeof(string));
                table.Columns.Add("Sku", typeof(string));
                table.Columns.Add("WarehouseId", typeof(Guid));
                table.Columns.Add("WarehouseName", typeof(string));
                table.Columns.Add("WarehouseCode", typeof(string));
                table.Columns.Add("QuantityOnHand", typeof(int));
                table.Columns.Add("QuantityReserved", typeof(int));
                table.Columns.Add("ActiveReservationQuantity", typeof(long));
                table.Columns.Add("RecordedMovementCount", typeof(long));
                table.Columns.Add("RecordedMovementQuantityChange", typeof(long));
                foreach (var row in Rows)
                    table.Rows.Add(row.InventoryId, row.ProductId, "Chair", "CHAIR", row.WarehouseId,
                        "Brussels", "BRU", row.OnHand, row.Reserved, row.Active, row.MovementCount, row.MovementChange);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
