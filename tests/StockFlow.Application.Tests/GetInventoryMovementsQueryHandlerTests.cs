using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Tests;

public sealed class GetInventoryMovementsQueryHandlerTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Handle_ForwardsAllFiltersAndTokenAndReturnsReaderResult()
    {
        var reader = new RecordingReader();
        var query = new GetInventoryMovementsQuery(2, 10, Guid.NewGuid(), Guid.NewGuid(),
            StockMovementType.Adjustment, Start, Start.AddDays(1));
        using var cancellation = new CancellationTokenSource();

        var result = await Handler(reader).HandleAsync(query, cancellation.Token);

        Assert.Same(reader.Result, result);
        Assert.Equal(query, reader.Query);
        Assert.Equal(cancellation.Token, reader.Token);
        Assert.Equal(1, reader.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockMovementType.Receipt)]
    [InlineData(StockMovementType.Removal)]
    [InlineData(StockMovementType.Adjustment)]
    public async Task Handle_AcceptsOptionalFiltersAndDefinedTypes(StockMovementType? type)
    {
        var reader = new RecordingReader();
        var query = new GetInventoryMovementsQuery(Type: type);
        await Handler(reader).HandleAsync(query);
        Assert.Equal(query, reader.Query);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(1, 100)]
    [InlineData(int.MaxValue, 1)]
    public async Task Handle_AcceptsPaginationBoundaries(int page, int size)
    {
        var reader = new RecordingReader();
        var query = new GetInventoryMovementsQuery(page, size);
        await Handler(reader).HandleAsync(query);
        Assert.Equal(query, reader.Query);
    }

    public static IEnumerable<object[]> InvalidQueries()
    {
        yield return [new GetInventoryMovementsQuery(PageNumber: 0), "PageNumber"];
        yield return [new GetInventoryMovementsQuery(PageNumber: -1), "PageNumber"];
        yield return [new GetInventoryMovementsQuery(PageSize: 0), "PageSize"];
        yield return [new GetInventoryMovementsQuery(PageSize: -1), "PageSize"];
        yield return [new GetInventoryMovementsQuery(PageSize: 101), "PageSize"];
        yield return [new GetInventoryMovementsQuery(int.MaxValue, 100), "PageNumber"];
        yield return [new GetInventoryMovementsQuery(ProductId: Guid.Empty), "ProductId"];
        yield return [new GetInventoryMovementsQuery(WarehouseId: Guid.Empty), "WarehouseId"];
        yield return [new GetInventoryMovementsQuery(Type: (StockMovementType)0), "Type"];
        yield return [new GetInventoryMovementsQuery(Type: (StockMovementType)999), "Type"];
        yield return [new GetInventoryMovementsQuery(From: default(DateTimeOffset)), "From"];
        yield return [new GetInventoryMovementsQuery(To: default(DateTimeOffset)), "To"];
        yield return [new GetInventoryMovementsQuery(From: Start.ToOffset(TimeSpan.FromHours(1))), "From"];
        yield return [new GetInventoryMovementsQuery(To: Start.ToOffset(TimeSpan.FromHours(-2))), "To"];
        yield return [new GetInventoryMovementsQuery(From: Start, To: Start), "To"];
        yield return [new GetInventoryMovementsQuery(From: Start, To: Start.AddTicks(-1)), "To"];
    }

    [Theory]
    [MemberData(nameof(InvalidQueries))]
    public async Task Handle_InvalidFiltersRejectedBeforeReading(GetInventoryMovementsQuery query, string field)
    {
        var reader = new RecordingReader();
        var error = await Assert.ThrowsAsync<RequestValidationException>(() => Handler(reader).HandleAsync(query));
        Assert.Equal(field, error.FieldName);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData("from")]
    [InlineData("to")]
    [InlineData("both")]
    public async Task Handle_AcceptsOpenEndedOrPositiveUtcIntervals(string bounds)
    {
        var reader = new RecordingReader();
        var query = new GetInventoryMovementsQuery(
            From: bounds == "to" ? null : Start,
            To: bounds == "from" ? null : Start.AddTicks(1));
        await Handler(reader).HandleAsync(query);
        Assert.Equal(query, reader.Query);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_MissingIdentityRejectedBeforeValidation(bool nullIdentity)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.UserId = nullIdentity ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            new GetInventoryMovementsQueryHandler(user, reader).HandleAsync(new(PageNumber: 0)));
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.InventoryReceive)]
    [InlineData(StockFlowPolicies.StockCountsRead)]
    public async Task Handle_RequiresInventoryReadBeforeValidation(string? permission)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.Permissions.Clear();
        if (permission is not null) user.Permissions.Add(permission);
        await Assert.ThrowsAsync<PermissionDeniedException>(() =>
            new GetInventoryMovementsQueryHandler(user, reader).HandleAsync(new(PageNumber: 0)));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_NullQueryRejectedWithoutReading()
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
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Handler(reader).HandleAsync(new(), cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_CancellationDuringPermissionCheckDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        var user = new CancellingUser(cancellation);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetInventoryMovementsQueryHandler(user, reader).HandleAsync(new(), cancellation.Token));
        Assert.Equal(StockFlowPolicies.InventoryRead, user.Permission);
        Assert.Equal(cancellation.Token, user.Token);
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Handle_ReaderFailureIsNotSwallowed()
    {
        var failure = new InvalidOperationException("Simulated reader failure");
        var reader = new RecordingReader { Failure = failure };
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => Handler(reader).HandleAsync(new()));
        Assert.Same(failure, actual);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_RejectsMissingDependencies(bool missingUser)
    {
        Assert.Throws<ArgumentNullException>(() => new GetInventoryMovementsQueryHandler(
            missingUser ? null! : ReadingUser(), missingUser ? new RecordingReader() : null!));
    }

    private static GetInventoryMovementsQueryHandler Handler(RecordingReader reader) => new(ReadingUser(), reader);

    private static FakeCurrentUser ReadingUser()
    {
        var user = new FakeCurrentUser { UserId = Guid.NewGuid() };
        user.Permissions.Add(StockFlowPolicies.InventoryRead);
        return user;
    }

    private sealed class RecordingReader : IInventoryMovementReadService
    {
        public int Calls { get; private set; }
        public GetInventoryMovementsQuery? Query { get; private set; }
        public CancellationToken Token { get; private set; }
        public Exception? Failure { get; init; }
        public GetInventoryMovementsResult Result { get; } = new([], 1, 20, 0);

        public Task<GetInventoryMovementsResult> GetPageAsync(int pageNumber, int pageSize,
            Guid? productId, Guid? warehouseId, StockMovementType? type,
            DateTimeOffset? from, DateTimeOffset? to, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            Query = new(pageNumber, pageSize, productId, warehouseId, type, from, to);
            Token = cancellationToken;
            return Failure is null ? Task.FromResult(Result) : Task.FromException<GetInventoryMovementsResult>(Failure);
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
