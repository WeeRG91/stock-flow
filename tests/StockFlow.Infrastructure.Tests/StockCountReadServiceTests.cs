using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.StockCounts;

namespace StockFlow.Infrastructure.Tests;

// Commands receive synthetic rows. No PostgreSQL connection or SQL execution occurs.
public sealed class StockCountReadServiceTests
{
    [Fact]
    public async Task Page_ProjectsSummaryAndCountWithStableOrderingWithoutTracking()
    {
        var commands = new SyntheticCommands();
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();

        var result = await new StockCountReadService(context)
            .GetPageAsync(2, 10, null, null, null, cancellation.Token);

        Assert.Equal(2, result.PageNumber);
        Assert.Equal(10, result.PageSize);
        Assert.Equal(15, result.TotalCount);
        var item = Assert.Single(result.Items);
        Assert.Equal(commands.CountId, item.Id);
        Assert.Equal(commands.WarehouseId, item.WarehouseId);
        Assert.Equal("BRU", item.WarehouseCode);
        Assert.Equal("Brussels", item.WarehouseName);
        Assert.Equal("Cycle count", item.Reference);
        Assert.Equal(StockCountStatus.Submitted, item.Status);
        Assert.Equal(commands.CreatedAt, item.CreatedAt);
        Assert.Equal(3, item.LineCount);
        Assert.Equal(2, commands.Commands.Count);
        Assert.Contains("count(*)", commands.Commands[0].Sql, StringComparison.OrdinalIgnoreCase);
        var page = commands.Commands[1];
        Assert.Contains("\"StockCountLines\"", page.Sql);
        Assert.Contains("ORDER BY s.\"CreatedAt\" DESC, s.\"Id\" DESC", page.Sql);
        Assert.Contains("LIMIT", page.Sql);
        Assert.Contains("OFFSET", page.Sql);
        Assert.DoesNotContain("\"CapturedInventoryVersion\"", page.Sql);
        Assert.All(commands.Commands, command => Assert.Equal(cancellation.Token, command.Token));
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Page_UsesSameWarehouseAndStatusFiltersForCountAndItems()
    {
        var commands = new SyntheticCommands();
        await using var context = CreateContext(commands);
        var warehouse = Guid.NewGuid();

        await new StockCountReadService(context).GetPageAsync(
            1, 20, StockCountStatus.Approved, null, warehouse);

        Assert.Equal(2, commands.Commands.Count);
        Assert.All(commands.Commands, command =>
        {
            Assert.Contains("WHERE", command.Sql);
            Assert.Contains("\"WarehouseId\" =", command.Sql);
            Assert.Contains("\"Status\" =", command.Sql);
            Assert.Contains(command.Values, value => Equals(value, warehouse));
            Assert.Contains(command.Values, value => Equals(value, (int)StockCountStatus.Approved));
        });
    }

    [Theory]
    [InlineData("Cycle", "%Cycle%")]
    [InlineData("50%", "%50\\%%")]
    [InlineData("BIN_1", "%BIN\\_1%")]
    [InlineData("A\\B", "%A\\\\B%")]
    [InlineData("O'Brien", "%O'Brien%")]
    public async Task Page_ParameterizesLiteralCaseInsensitiveSearch(string search, string expectedPattern)
    {
        var commands = new SyntheticCommands();
        await using var context = CreateContext(commands);

        await new StockCountReadService(context).GetPageAsync(1, 20, null, search, null);

        Assert.Equal(2, commands.Commands.Count);
        Assert.All(commands.Commands, command =>
        {
            Assert.Contains("ILIKE", command.Sql);
            Assert.Contains("\"Reference\"", command.Sql);
            Assert.Contains("\"WarehouseCode\"", command.Sql);
            Assert.Contains("\"WarehouseName\"", command.Sql);
            Assert.Contains(command.Values, value => Equals(value, expectedPattern));
        });
    }

    [Fact]
    public async Task Page_NoFiltersOmitsWhereAndCanReturnAnEmptyPage()
    {
        var commands = new SyntheticCommands { Empty = true };
        await using var context = CreateContext(commands);

        var result = await new StockCountReadService(context).GetPageAsync(1, 20, null, null, null);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(2, commands.Commands.Count);
        Assert.DoesNotContain("WHERE", commands.Commands[0].Sql);
        Assert.DoesNotContain("ILIKE", commands.Commands[1].Sql);
        Assert.Empty(context.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Page_CancelledRequestDoesNotOpenAConnection()
    {
        var commands = new SyntheticCommands();
        await using var context = CreateContext(commands);
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new StockCountReadService(context).GetPageAsync(1, 20, null, null, null, cancellation.Token));

        Assert.Empty(commands.Commands);
        Assert.Equal(0, commands.OpenAttempts);
    }

    [Fact]
    public void Constructor_RejectsNullContext() =>
        Assert.Throws<ArgumentNullException>(() => new StockCountReadService(null!));

    private static StockFlowDbContext CreateContext(SyntheticCommands commands) => new(
        new DbContextOptionsBuilder<StockFlowDbContext>()
            .UseNpgsql("Host=localhost;Database=unused_stock_count_read_test")
            .AddInterceptors(new SuppressConnections(commands), commands).Options);

    private sealed record CapturedCommand(string Sql, object?[] Values, CancellationToken Token);

    private sealed class SuppressConnections(SyntheticCommands commands) : DbConnectionInterceptor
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

    private sealed class SyntheticCommands : DbCommandInterceptor
    {
        public Guid CountId { get; } = Guid.NewGuid();
        public Guid WarehouseId { get; } = Guid.NewGuid();
        public DateTimeOffset CreatedAt { get; } = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        public bool Empty { get; init; }
        public int OpenAttempts { get; set; }
        public List<CapturedCommand> Commands { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Commands.Add(new(command.CommandText,
                command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray(), cancellationToken));
            var table = new DataTable();
            if (Commands.Count == 1)
            {
                table.Columns.Add("Count", typeof(int));
                table.Rows.Add(Empty ? 0 : 15);
            }
            else
            {
                table.Columns.Add("Id", typeof(Guid));
                table.Columns.Add("WarehouseId", typeof(Guid));
                table.Columns.Add("WarehouseCode", typeof(string));
                table.Columns.Add("WarehouseName", typeof(string));
                table.Columns.Add("Reference", typeof(string));
                table.Columns.Add("Status", typeof(int));
                table.Columns.Add("CreatedAt", typeof(DateTimeOffset));
                table.Columns.Add("LineCount", typeof(int));
                if (!Empty)
                    table.Rows.Add(CountId, WarehouseId, "BRU", "Brussels", "Cycle count",
                        (int)StockCountStatus.Submitted, CreatedAt, 3);
            }
            return ValueTask.FromResult(InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader()));
        }
    }
}
