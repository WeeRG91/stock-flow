using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;
using StockFlow.Application.Tests.Fakes;

namespace StockFlow.Application.Tests;

public sealed class GetOutstandingTransfersQueryHandlerTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Handle_ForwardsOptionalFiltersAndTokenAndReturnsReaderResult(bool product, bool warehouse)
    {
        var reader = new RecordingReader();
        var query = new GetOutstandingTransfersQuery(2, 10,
            product ? Guid.NewGuid() : null, warehouse ? Guid.NewGuid() : null);
        using var cancellation = new CancellationTokenSource();

        var result = await Handler(reader).HandleAsync(query, cancellation.Token);

        Assert.Same(reader.Result, result);
        Assert.Equal(query, reader.Query);
        Assert.Equal(cancellation.Token, reader.Token);
        Assert.Equal(1, reader.Calls);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 1)]
    public async Task Handle_AcceptsPaginationBoundaries(int page, int size)
    {
        var reader = new RecordingReader();
        var query = new GetOutstandingTransfersQuery(page, size);
        await Handler(reader).HandleAsync(query);
        Assert.Equal(query, reader.Query);
    }

    [Theory]
    [InlineData(0, 20, "PageNumber")]
    [InlineData(-1, 20, "PageNumber")]
    [InlineData(1, 0, "PageSize")]
    [InlineData(1, -1, "PageSize")]
    [InlineData(1, 101, "PageSize")]
    [InlineData(int.MaxValue, 100, "PageNumber")]
    public async Task Handle_InvalidPaginationRejectedBeforeReading(int page, int size, string field)
    {
        var reader = new RecordingReader();
        var failure = await Assert.ThrowsAsync<RequestValidationException>(() => Handler(reader)
            .HandleAsync(new GetOutstandingTransfersQuery(page, size)));
        Assert.Equal(field, failure.FieldName);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(true, "ProductId")]
    [InlineData(false, "WarehouseId")]
    public async Task Handle_EmptyFilterIdentifierRejectedBeforeReading(bool product, string field)
    {
        var reader = new RecordingReader();
        var query = new GetOutstandingTransfersQuery(
            ProductId: product ? Guid.Empty : null, WarehouseId: product ? null : Guid.Empty);
        var failure = await Assert.ThrowsAsync<RequestValidationException>(() => Handler(reader).HandleAsync(query));
        Assert.Equal(field, failure.FieldName);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_InvalidIdentityRejectedBeforeValidationOrReading(bool nullUser)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            new GetOutstandingTransfersQueryHandler(user, reader).HandleAsync(new(PageNumber: 0)));
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.TransfersDispatch)]
    [InlineData(StockFlowPolicies.InventoryRead)]
    public async Task Handle_RequiresTransfersReadBeforeValidationOrReading(string? permission)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.Permissions.Clear();
        if (permission is not null) user.Permissions.Add(permission);
        await Assert.ThrowsAsync<PermissionDeniedException>(() =>
            new GetOutstandingTransfersQueryHandler(user, reader).HandleAsync(new(PageNumber: 0)));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_NullQueryDoesNotRead()
    {
        var reader = new RecordingReader();
        await Assert.ThrowsAsync<ArgumentNullException>(() => Handler(reader).HandleAsync(null!));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_PreCancelledTokenDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Handler(reader).HandleAsync(new(), cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_CancellationDuringPermissionCheckDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        var user = new CancellingUser(cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetOutstandingTransfersQueryHandler(user, reader).HandleAsync(new(), cancellation.Token));
        Assert.Equal(StockFlowPolicies.TransfersRead, user.Permission);
        Assert.Equal(cancellation.Token, user.Token);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_ReaderFailureIsNotSwallowed()
    {
        var failure = new InvalidOperationException("Simulated outstanding-transfer read failure");
        var reader = new RecordingReader { Failure = failure };
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => Handler(reader).HandleAsync(new()));
        Assert.Same(failure, actual);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_RejectsMissingDependencies(bool missingUser)
    {
        Assert.Throws<ArgumentNullException>(() => new GetOutstandingTransfersQueryHandler(
            missingUser ? null! : ReadingUser(), missingUser ? new RecordingReader() : null!));
    }

    private static GetOutstandingTransfersQueryHandler Handler(RecordingReader reader) => new(ReadingUser(), reader);

    private static FakeCurrentUser ReadingUser()
    {
        var user = new FakeCurrentUser { UserId = Guid.NewGuid() };
        user.Permissions.Add(StockFlowPolicies.TransfersRead);
        return user;
    }

    private sealed class RecordingReader : IOutstandingTransferReadService
    {
        public int Calls { get; private set; }
        public GetOutstandingTransfersQuery? Query { get; private set; }
        public CancellationToken Token { get; private set; }
        public Exception? Failure { get; init; }
        public GetOutstandingTransfersResult Result { get; } = new([], 1, 20, 0);

        public Task<GetOutstandingTransfersResult> GetPageAsync(int pageNumber, int pageSize,
            Guid? productId, Guid? warehouseId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Query = new(pageNumber, pageSize, productId, warehouseId);
            Token = cancellationToken;
            return Failure is null ? Task.FromResult(Result) : Task.FromException<GetOutstandingTransfersResult>(Failure);
        }
    }

    private sealed class CancellingUser(CancellationTokenSource cancellation) : ICurrentUser
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public string? Permission { get; private set; }
        public CancellationToken Token { get; private set; }
        public Task<bool> HasPermissionAsync(string permission, CancellationToken cancellationToken = default)
        {
            Permission = permission;
            Token = cancellationToken;
            cancellation.Cancel();
            return Task.FromResult(true);
        }
    }
}
