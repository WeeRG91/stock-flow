using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Tests;

public sealed class GetStockCountsQueryHandlerTests
{
    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(" \t ", null)]
    [InlineData("  BRU  ", "BRU")]
    [InlineData("  Cycle count  ", "Cycle count")]
    public async Task List_ForwardsNormalizedFiltersAndCancellationAndReturnsReaderResult(
        string? search, string? expected)
    {
        var reader = new RecordingReader();
        var warehouseId = Guid.NewGuid();
        var query = new GetStockCountsQuery(2, 10, StockCountStatus.Submitted, search, warehouseId);
        using var cancellation = new CancellationTokenSource();

        var result = await new GetStockCountsQueryHandler(ReadingUser(), reader)
            .HandleAsync(query, cancellation.Token);

        Assert.Same(reader.Result, result);
        Assert.Equal(query with { Search = expected }, reader.Query);
        Assert.Equal(cancellation.Token, reader.Token);
        Assert.Equal(1, reader.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task List_AcceptsEveryDefinedStatusAndOptionalFilters(StockCountStatus? status)
    {
        var reader = new RecordingReader();
        var query = new GetStockCountsQuery(Status: status);

        await new GetStockCountsQueryHandler(ReadingUser(), reader).HandleAsync(query);

        Assert.Equal(query, reader.Query);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 1)]
    public async Task List_AcceptsSupportedPaginationBoundaries(int page, int size)
    {
        var reader = new RecordingReader();
        var query = new GetStockCountsQuery(page, size);

        await new GetStockCountsQueryHandler(ReadingUser(), reader).HandleAsync(query);

        Assert.Equal(query, reader.Query);
    }

    [Theory]
    [InlineData(0, 20, null, "PageNumber")]
    [InlineData(-1, 20, null, "PageNumber")]
    [InlineData(1, 0, null, "PageSize")]
    [InlineData(1, -1, null, "PageSize")]
    [InlineData(1, 101, null, "PageSize")]
    [InlineData(1, 20, 0, "Status")]
    [InlineData(1, 20, 999, "Status")]
    [InlineData(int.MaxValue, 100, null, "PageNumber")]
    public async Task List_InvalidPaginationOrStatusRejectedBeforeRead(
        int page, int size, int? status, string field)
    {
        var reader = new RecordingReader();
        var query = new GetStockCountsQuery(page, size, status is null ? null : (StockCountStatus)status.Value);

        var failure = await Assert.ThrowsAsync<RequestValidationException>(() =>
            new GetStockCountsQueryHandler(ReadingUser(), reader).HandleAsync(query));

        Assert.Equal(field, failure.FieldName);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task List_EmptyWarehouseIdentifierRejectedBeforeRead()
    {
        var reader = new RecordingReader();
        var failure = await Assert.ThrowsAsync<RequestValidationException>(() =>
            new GetStockCountsQueryHandler(ReadingUser(), reader)
                .HandleAsync(new GetStockCountsQuery(WarehouseId: Guid.Empty)));
        Assert.Equal("WarehouseId", failure.FieldName);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task List_InvalidUserRejectedBeforeValidationOrRead(bool nullUser)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            new GetStockCountsQueryHandler(user, reader).HandleAsync(new GetStockCountsQuery(PageNumber: 0)));
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.StockCountsManage)]
    [InlineData(StockFlowPolicies.StockCountsSubmit)]
    [InlineData(StockFlowPolicies.StockCountsReview)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    [InlineData(StockFlowPolicies.InventoryRead)]
    public async Task List_RequiresExplicitReadCapability(string? capability)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.Permissions.Clear();
        if (capability is not null) user.Permissions.Add(capability);
        await Assert.ThrowsAsync<PermissionDeniedException>(() =>
            new GetStockCountsQueryHandler(user, reader).HandleAsync(new GetStockCountsQuery()));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task List_NullQueryDoesNotRead()
    {
        var reader = new RecordingReader();
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            new GetStockCountsQueryHandler(ReadingUser(), reader).HandleAsync(null!));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task List_PreCancelledTokenDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetStockCountsQueryHandler(ReadingUser(), reader)
                .HandleAsync(new GetStockCountsQuery(), cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task List_CancellationDuringPermissionCheckDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetStockCountsQueryHandler(new CancellingUser(cancellation), reader)
                .HandleAsync(new GetStockCountsQuery(), cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_RejectsMissingDependencies(bool missingUser)
    {
        Assert.Throws<ArgumentNullException>(() => new GetStockCountsQueryHandler(
            missingUser ? null! : ReadingUser(), missingUser ? new RecordingReader() : null!));
    }

    [Fact]
    public async Task List_ReaderFailureIsNotSwallowed()
    {
        var failure = new InvalidOperationException("Simulated reader failure");
        var reader = new RecordingReader { Failure = failure };
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GetStockCountsQueryHandler(ReadingUser(), reader).HandleAsync(new GetStockCountsQuery()));
        Assert.Same(failure, actual);
    }

    private static FakeCurrentUser ReadingUser()
    {
        var user = new FakeCurrentUser { UserId = Guid.NewGuid() };
        user.Permissions.Add(StockFlowPolicies.StockCountsRead);
        return user;
    }

    private sealed class RecordingReader : IStockCountReadService
    {
        public int Calls { get; private set; }
        public GetStockCountsQuery? Query { get; private set; }
        public CancellationToken Token { get; private set; }
        public Exception? Failure { get; init; }
        public GetStockCountsResult Result { get; } = new(
            [new StockCountSummaryDto(Guid.NewGuid(), Guid.NewGuid(), "BRU", "Brussels", "Cycle count",
                StockCountStatus.Submitted, new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero), 3)],
            2, 10, 11);

        public Task<GetStockCountsResult> GetPageAsync(int pageNumber, int pageSize,
            StockCountStatus? status, string? search, Guid? warehouseId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Query = new(pageNumber, pageSize, status, search, warehouseId);
            Token = cancellationToken;
            return Failure is null ? Task.FromResult(Result) : Task.FromException<GetStockCountsResult>(Failure);
        }

        public Task<StockCountDetailsDto?> GetByIdAsync(
            Guid stockCountId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The list handler must not request count details.");
    }

    private sealed class CancellingUser(CancellationTokenSource cancellation) : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public Task<bool> HasPermissionAsync(string permission, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            return Task.FromResult(true);
        }
    }
}
