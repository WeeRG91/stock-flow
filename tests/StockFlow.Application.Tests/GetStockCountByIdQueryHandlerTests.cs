using StockFlow.Application.Abstractions;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.GetStockCountById;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Application.Tests.Fakes;
using StockFlow.Domain.Enums;

namespace StockFlow.Application.Tests;

public sealed class GetStockCountByIdQueryHandlerTests
{
    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Details_ReturnsReaderContractForEveryLifecycleStatus(StockCountStatus status)
    {
        var details = CreateDetails(status);
        var reader = new RecordingReader { Result = details };
        using var cancellation = new CancellationTokenSource();

        var result = await new GetStockCountByIdQueryHandler(ReadingUser(), reader)
            .HandleAsync(new(details.Id), cancellation.Token);

        Assert.Same(details, result);
        Assert.Equal(details.Id, reader.ReceivedId);
        Assert.Equal(cancellation.Token, reader.Token);
        Assert.Equal(1, reader.Calls);
        Assert.Equal(-2, result.Lines[0].Variance);
        Assert.Equal(0, result.Lines[1].Variance);
        Assert.Null(result.Lines[1].StockMovementId);
    }

    [Fact]
    public async Task Details_MissingCountIsTranslatedToResourceNotFound()
    {
        var reader = new RecordingReader();
        var id = Guid.NewGuid();

        var failure = await Assert.ThrowsAsync<ResourceNotFoundException>(() =>
            new GetStockCountByIdQueryHandler(ReadingUser(), reader).HandleAsync(new(id)));

        Assert.Equal("Stock count", failure.ResourceName);
        Assert.Equal(id, failure.ResourceId);
        Assert.Equal(1, reader.Calls);
    }

    [Fact]
    public async Task Details_NullQueryDoesNotRead()
    {
        var reader = new RecordingReader();
        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            new GetStockCountByIdQueryHandler(ReadingUser(), reader).HandleAsync(null!));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Details_EmptyIdentifierDoesNotRead()
    {
        var reader = new RecordingReader();
        var failure = await Assert.ThrowsAsync<RequestValidationException>(() =>
            new GetStockCountByIdQueryHandler(ReadingUser(), reader).HandleAsync(new(Guid.Empty)));
        Assert.Equal("StockCountId", failure.FieldName);
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Details_InvalidUserRejectedBeforeValidation(bool nullUser)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.UserId = nullUser ? null : Guid.Empty;
        await Assert.ThrowsAsync<AuthenticationRequiredException>(() =>
            new GetStockCountByIdQueryHandler(user, reader).HandleAsync(new(Guid.Empty)));
        Assert.Equal(0, reader.Calls);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(StockFlowPolicies.StockCountsManage)]
    [InlineData(StockFlowPolicies.StockCountsSubmit)]
    [InlineData(StockFlowPolicies.StockCountsReview)]
    [InlineData(StockFlowPolicies.StockCountsApply)]
    [InlineData(StockFlowPolicies.InventoryRead)]
    public async Task Details_RequiresExplicitReadCapability(string? capability)
    {
        var reader = new RecordingReader();
        var user = ReadingUser();
        user.Permissions.Clear();
        if (capability is not null) user.Permissions.Add(capability);
        await Assert.ThrowsAsync<PermissionDeniedException>(() =>
            new GetStockCountByIdQueryHandler(user, reader).HandleAsync(new(Guid.NewGuid())));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Details_PreCancelledRequestDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetStockCountByIdQueryHandler(ReadingUser(), reader)
                .HandleAsync(new(Guid.NewGuid()), cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Details_CancellationDuringPermissionCheckDoesNotRead()
    {
        var reader = new RecordingReader();
        using var cancellation = new CancellationTokenSource();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new GetStockCountByIdQueryHandler(new CancellingUser(cancellation), reader)
                .HandleAsync(new(Guid.NewGuid()), cancellation.Token));
        Assert.Equal(0, reader.Calls);
    }

    [Fact]
    public async Task Details_ReaderFailureIsNotDisguisedAsMissingResource()
    {
        var failure = new InvalidOperationException("Simulated reader failure");
        var reader = new RecordingReader { Failure = failure };
        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new GetStockCountByIdQueryHandler(ReadingUser(), reader).HandleAsync(new(Guid.NewGuid())));
        Assert.Same(failure, actual);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_RejectsMissingDependencies(bool missingUser) =>
        Assert.Throws<ArgumentNullException>(() => new GetStockCountByIdQueryHandler(
            missingUser ? null! : ReadingUser(), missingUser ? new RecordingReader() : null!));

    private static FakeCurrentUser ReadingUser()
    {
        var user = new FakeCurrentUser { UserId = Guid.NewGuid() };
        user.Permissions.Add(StockFlowPolicies.StockCountsRead);
        return user;
    }

    private static StockCountDetailsDto CreateDetails(StockCountStatus status)
    {
        var time = new DateTimeOffset(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        var submitted = status != StockCountStatus.Draft;
        var reviewed = status is StockCountStatus.Approved or StockCountStatus.Rejected or StockCountStatus.Applied;
        var applied = status == StockCountStatus.Applied;
        return new(Guid.NewGuid(), Guid.NewGuid(), "BRU", "Brussels", "Physical count", status,
            time, Guid.NewGuid(), submitted ? time.AddMinutes(2) : null, submitted ? Guid.NewGuid() : null,
            reviewed ? time.AddMinutes(3) : null, reviewed ? Guid.NewGuid() : null, reviewed ? "Reviewed" : null,
            applied ? time.AddMinutes(4) : null, applied ? Guid.NewGuid() : null, Guid.NewGuid(),
            [new StockCountLineDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "CHAIR", "Chair",
                10, 8, "123", time.AddMinutes(1), Guid.NewGuid(), "Counted", applied ? Guid.NewGuid() : null),
             new StockCountLineDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "DESK", "Desk",
                5, 5, "456", time.AddMinutes(1), Guid.NewGuid(), "Counted", null)]);
    }

    private sealed class RecordingReader : IStockCountReadService
    {
        public StockCountDetailsDto? Result { get; init; }
        public Exception? Failure { get; init; }
        public int Calls { get; private set; }
        public Guid ReceivedId { get; private set; }
        public CancellationToken Token { get; private set; }

        public Task<StockCountDetailsDto?> GetByIdAsync(Guid stockCountId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Calls++;
            ReceivedId = stockCountId;
            Token = cancellationToken;
            return Failure is null ? Task.FromResult(Result) : Task.FromException<StockCountDetailsDto?>(Failure);
        }

        public Task<GetStockCountsResult> GetPageAsync(int pageNumber, int pageSize,
            StockCountStatus? status, string? search, Guid? warehouseId, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("The details handler must not request a list.");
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
