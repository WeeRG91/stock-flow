using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Inventory.GetInventoryMovements;
using StockFlow.Infrastructure.Persistence;

namespace StockFlow.Infrastructure.Tests;

// PostgreSQL SQL translation is exercised, but commands return synthetic rows.
// No PostgreSQL connection or database execution occurs.
public sealed class InventoryMovementReadServiceTests
{
    [Fact]
    public async Task Page_TranslatesJoinsAttributionAndBoundedStableOrdering()
    {
        var commands = new Commands();
        await using var context = Context(commands);
        using var cancellation = new CancellationTokenSource();
        var result = await new InventoryMovementReadService(context)
            .GetPageAsync(2, 10, null, null, null, null, null, cancellation.Token);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(2, commands.Sql.Count);
        Assert.Contains("count(*)", commands.Sql[0], StringComparison.OrdinalIgnoreCase);
        var sql = commands.Sql[1];
        Assert.Contains("\"Products\"", sql);
        Assert.Contains("\"Warehouses\"", sql);
        Assert.Contains("\"StockCounts\"", sql);
        Assert.Contains("\"AppliedByUserId\"", sql);
        Assert.Contains("\"AppliedAt\" IS NOT NULL", sql);
        Assert.Matches("COALESCE\\([^,]*\\.\"ActorUserId\",", sql);
        Assert.Contains("\"GoodsReceipts\"", sql);
        Assert.Contains("\"PurchaseOrderId\"", sql);
        Assert.Contains("\"TransferReceipts\"", sql);
        Assert.Matches("COALESCE\\([^,]*\\.\"TransferId\",", sql);
        Assert.Contains("ORDER BY", sql);
        Assert.Contains("\"OccurredAt\" DESC", sql);
        Assert.Contains("\"Id\" DESC", sql);
        Assert.Contains("LIMIT", sql);
        Assert.Contains("OFFSET", sql);
        Assert.Contains(commands.Values[1], value => Equals(value, 10));
        Assert.All(commands.Tokens, token => Assert.Equal(cancellation.Token, token));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Page_FiltersAreParameterizedInBothCommands(bool productFilter, bool warehouseFilter)
    {
        var commands = new Commands();
        await using var context = Context(commands);
        Guid? product = productFilter ? Guid.NewGuid() : null;
        Guid? warehouse = warehouseFilter ? Guid.NewGuid() : null;
        var start = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        var end = start.AddDays(1);
        await new InventoryMovementReadService(context).GetPageAsync(
            1, 20, product, warehouse, StockMovementType.Removal, start, end);

        Assert.Equal(2, commands.Sql.Count);
        for (var index = 0; index < commands.Sql.Count; index++)
        {
            var sql = commands.Sql[index];
            Assert.Contains("EXISTS", sql);
            Assert.Contains("\"Type\" =", sql);
            Assert.Contains("\"OccurredAt\" >=", sql);
            Assert.Contains("\"OccurredAt\" <", sql);
            Assert.Contains(commands.Values[index], value => Equals(value, (int)StockMovementType.Removal));
            Assert.Contains(commands.Values[index], value => Equals(value, start));
            Assert.Contains(commands.Values[index], value => Equals(value, end));
            if (product.HasValue)
                Assert.Contains(commands.Values[index], value => Equals(value, product.Value));
            if (warehouse.HasValue)
                Assert.Contains(commands.Values[index], value => Equals(value, warehouse.Value));
        }
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task Page_MaterializesProjectedActorAndNullableSourceReferences(bool knownActor, bool stockCountSource)
    {
        var commands = new Commands
        {
            ReturnItem = true,
            ActorId = knownActor ? Guid.NewGuid() : null,
            CountId = stockCountSource ? Guid.NewGuid() : null,
            CountLineId = stockCountSource ? Guid.NewGuid() : null
        };
        await using var context = Context(commands);

        var result = await new InventoryMovementReadService(context)
            .GetPageAsync(1, 20, null, null, null, null, null);

        var movement = Assert.Single(result.Items);
        Assert.Equal(commands.MovementId, movement.Id);
        Assert.Equal(commands.InventoryId, movement.InventoryId);
        Assert.Equal(commands.ProductId, movement.ProductId);
        Assert.Equal(commands.WarehouseId, movement.WarehouseId);
        Assert.Equal("Chair", movement.ProductName);
        Assert.Equal("CHAIR", movement.Sku);
        Assert.Equal("Brussels", movement.WarehouseName);
        Assert.Equal("BRU", movement.WarehouseCode);
        Assert.Equal(-2, movement.QuantityChange);
        Assert.Equal(StockMovementType.Adjustment, movement.Type);
        Assert.Equal("Recorded adjustment", movement.Reason);
        Assert.Equal(commands.OccurredAt, movement.OccurredAt);
        Assert.Equal(commands.ActorId, movement.ActorUserId);
        Assert.Equal(commands.CountId, movement.StockCountId);
        Assert.Equal(commands.CountLineId, movement.StockCountLineId);
        Assert.Equal(1, result.TotalCount);
        Assert.Equal(2, commands.Sql.Count);
        Assert.Empty(context.ChangeTracker.Entries());
        // The interceptor supplies the projected actor. SQL precedence is checked separately;
        // these rows do not execute or prove PostgreSQL COALESCE behavior.
    }

    [Theory]
    [InlineData("goodsReceipt")]
    [InlineData("dispatch")]
    [InlineData("transferReceipt")]
    [InlineData("reservation")]
    [InlineData("unknown")]
    public async Task Page_MaterializesProjectedSourceAndParentIdsWithoutExtraCommands(string source)
    {
        var commands = new Commands
        {
            ReturnItem = true,
            GoodsReceiptId = source == "goodsReceipt" ? Guid.NewGuid() : null,
            PurchaseOrderId = source == "goodsReceipt" ? Guid.NewGuid() : null,
            TransferId = source is "dispatch" or "transferReceipt" ? Guid.NewGuid() : null,
            TransferReceiptId = source == "transferReceipt" ? Guid.NewGuid() : null,
            ReservationId = source == "reservation" ? Guid.NewGuid() : null,
            Type = source is "goodsReceipt" or "transferReceipt" ? StockMovementType.Receipt : StockMovementType.Removal,
            Quantity = source is "goodsReceipt" or "transferReceipt" ? 5 : -5
        };
        await using var context = Context(commands);

        var result = await new InventoryMovementReadService(context)
            .GetPageAsync(1, 20, null, null, null, null, null);

        var movement = Assert.Single(result.Items);
        Assert.Equal(commands.GoodsReceiptId, movement.GoodsReceiptId);
        Assert.Equal(commands.PurchaseOrderId, movement.PurchaseOrderId);
        Assert.Equal(commands.TransferId, movement.TransferId);
        Assert.Equal(commands.TransferReceiptId, movement.TransferReceiptId);
        Assert.Equal(commands.ReservationId, movement.StockReservationId);
        Assert.Equal(commands.Type, movement.Type);
        Assert.Equal(commands.Quantity, movement.QuantityChange);
        Assert.Equal(2, commands.Sql.Count);
        Assert.Empty(context.ChangeTracker.Entries());
        // Parent IDs are synthetic projected values: SQL translation is checked above,
        // while actual joins and subqueries are not executed against PostgreSQL.
    }

    [Fact]
    public async Task Page_PreCancelledRequestDoesNotOpenConnection()
    {
        var commands = new Commands();
        await using var context = Context(commands);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new InventoryMovementReadService(context)
            .GetPageAsync(1, 20, null, null, null, null, null, cancellation.Token));
        Assert.Equal(0, commands.OpenAttempts);
        Assert.Empty(commands.Sql);
    }

    [Fact]
    public async Task Page_DatabaseFailureIsNotSwallowed()
    {
        var failure = new InvalidOperationException("Simulated reader failure");
        var commands = new Commands { Failure = failure };
        await using var context = Context(commands);
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => new InventoryMovementReadService(context)
            .GetPageAsync(1, 20, null, null, null, null, null));
        Assert.Same(failure, actual);
    }

    [Fact]
    public void Constructor_RejectsMissingContext() =>
        Assert.Throws<ArgumentNullException>(() => new InventoryMovementReadService(null!));

    private static StockFlowDbContext Context(Commands commands) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_movement_read_test")
            .AddInterceptors(new SuppressConnections(commands), commands).Options);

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
        public List<string> Sql { get; } = [];
        public List<object?[]> Values { get; } = [];
        public List<CancellationToken> Tokens { get; } = [];
        public int OpenAttempts { get; set; }
        public Exception? Failure { get; init; }
        public bool ReturnItem { get; init; }
        public Guid MovementId { get; } = Guid.NewGuid();
        public Guid InventoryId { get; } = Guid.NewGuid();
        public Guid ProductId { get; } = Guid.NewGuid();
        public Guid WarehouseId { get; } = Guid.NewGuid();
        public Guid? ActorId { get; init; }
        public Guid? CountId { get; init; }
        public Guid? CountLineId { get; init; }
        public Guid? GoodsReceiptId { get; init; }
        public Guid? PurchaseOrderId { get; init; }
        public Guid? TransferId { get; init; }
        public Guid? TransferReceiptId { get; init; }
        public Guid? ReservationId { get; init; }
        public StockMovementType Type { get; init; } = StockMovementType.Adjustment;
        public int Quantity { get; init; } = -2;
        public DateTimeOffset OccurredAt { get; } = new(2026, 12, 16, 10, 0, 0, TimeSpan.Zero);

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Failure is not null) throw Failure;
            Sql.Add(command.CommandText);
            Values.Add(command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray());
            Tokens.Add(cancellationToken);
            var table = new DataTable();
            if (Sql.Count == 1)
            {
                table.Columns.Add("Count", typeof(int));
                table.Rows.Add(ReturnItem ? 1 : 0);
            }
            else if (ReturnItem)
            {
                table.Columns.Add("Id", typeof(Guid));
                table.Columns.Add("InventoryId", typeof(Guid));
                table.Columns.Add("ProductId", typeof(Guid));
                table.Columns.Add("ProductName", typeof(string));
                table.Columns.Add("Sku", typeof(string));
                table.Columns.Add("WarehouseId", typeof(Guid));
                table.Columns.Add("WarehouseName", typeof(string));
                table.Columns.Add("WarehouseCode", typeof(string));
                table.Columns.Add("QuantityChange", typeof(int));
                table.Columns.Add("Type", typeof(int));
                table.Columns.Add("Reason", typeof(string));
                table.Columns.Add("OccurredAt", typeof(DateTimeOffset));
                table.Columns.Add("StockCountId", typeof(Guid));
                table.Columns.Add("StockCountLineId", typeof(Guid));
                table.Columns.Add("ActorUserId", typeof(Guid));
                table.Columns.Add("GoodsReceiptId", typeof(Guid));
                table.Columns.Add("PurchaseOrderId", typeof(Guid));
                table.Columns.Add("TransferId", typeof(Guid));
                table.Columns.Add("TransferReceiptId", typeof(Guid));
                table.Columns.Add("StockReservationId", typeof(Guid));
                table.Rows.Add(MovementId, InventoryId, ProductId, "Chair", "CHAIR", WarehouseId,
                    "Brussels", "BRU", Quantity, (int)Type, "Recorded adjustment",
                    OccurredAt, (object?)CountId ?? DBNull.Value,
                    (object?)CountLineId ?? DBNull.Value, (object?)ActorId ?? DBNull.Value,
                    (object?)GoodsReceiptId ?? DBNull.Value, (object?)PurchaseOrderId ?? DBNull.Value,
                    (object?)TransferId ?? DBNull.Value, (object?)TransferReceiptId ?? DBNull.Value,
                    (object?)ReservationId ?? DBNull.Value);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
