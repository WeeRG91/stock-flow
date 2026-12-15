using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StockFlow.Application.Authorization;
using StockFlow.Application.StockCounts;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class GetStockCountByIdEndpointTests
{
    private const string Endpoint = "/api/stock-counts";

    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Details_ReturnsSnapshotsLifecycleHistoryAndAdjustmentReferences(StockCountStatus status)
    {
        using var factory = new StockFlowApiFactory();
        var details = CreateDetails(factory, status);
        factory.StockCountReader.Details = details;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}/{details.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<StockCountDetailsDto>();
        Assert.NotNull(result);
        Assert.Equal(details with { Lines = result.Lines }, result);
        Assert.Equal(details.Lines.ToArray(), result.Lines.ToArray());
        Assert.Equal(-2, result.Lines[0].Variance);
        Assert.Equal(0, result.Lines[1].Variance);
        Assert.Null(result.Lines[1].StockMovementId);
        if (status == StockCountStatus.Applied)
            Assert.NotNull(result.Lines[0].StockMovementId);
        else
            Assert.Null(result.Lines[0].StockMovementId);
        Assert.Equal(details.Id, factory.StockCountReader.ReceivedId);
        Assert.Equal(1, factory.StockCountReader.DetailsCallCount);
        Assert.Equal(0, factory.StockCountReader.PageCallCount);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData(StockFlowRoles.Viewer)]
    public async Task Details_AllReadRolesCanViewHistoricalCounts(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        var details = CreateDetails(factory, StockCountStatus.Applied);
        factory.StockCountReader.Details = details;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}/{details.Id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, factory.StockCountReader.DetailsCallCount);
    }

    [Theory]
    [InlineData(false, "Administrator", HttpStatusCode.Unauthorized)]
    [InlineData(true, "UnknownRole", HttpStatusCode.Forbidden)]
    [InlineData(true, "", HttpStatusCode.Forbidden)]
    public async Task Details_UnauthorizedUsersCannotRead(bool authenticated, string role, HttpStatusCode status)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.IsAuthenticated = authenticated;
        factory.User.Roles = string.IsNullOrEmpty(role) ? [] : [role];
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}/{Guid.NewGuid()}");

        await AssertProblem(response, status);
        Assert.Equal(0, factory.StockCountReader.DetailsCallCount);
    }

    [Fact]
    public async Task Details_MissingCountReturnsNotFoundProblem()
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        var id = Guid.NewGuid();

        using var response = await client.GetAsync($"{Endpoint}/{id}");

        await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal(id, factory.StockCountReader.ReceivedId);
        Assert.Equal(1, factory.StockCountReader.DetailsCallCount);
    }

    [Fact]
    public async Task Details_EmptyGuidReturnsValidationProblemWithoutReading()
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}/{Guid.Empty}");

        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty("StockCountId", out _));
        Assert.Equal(0, factory.StockCountReader.DetailsCallCount);
    }

    [Fact]
    public async Task Details_MalformedGuidDoesNotMatchTheRoute()
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}/not-a-guid");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.StockCountReader.DetailsCallCount);
    }

    [Fact]
    public async Task Details_UnexpectedFailureReturnsSafeServerProblem()
    {
        using var factory = new StockFlowApiFactory();
        const string privateDetail = "Private database connection information";
        factory.StockCountReader.ReadException = new InvalidOperationException(privateDetail);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}/{Guid.NewGuid()}");

        var problem = await AssertProblem(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        Assert.Equal(1, factory.StockCountReader.DetailsCallCount);
    }

    private static StockCountDetailsDto CreateDetails(StockFlowApiFactory factory, StockCountStatus status)
    {
        var time = factory.OccurredAt;
        var submitted = status != StockCountStatus.Draft;
        var reviewed = status is StockCountStatus.Approved or StockCountStatus.Rejected or StockCountStatus.Applied;
        var applied = status == StockCountStatus.Applied;
        return new(Guid.NewGuid(), factory.Warehouse.Id, "HISTORICAL-BRU", "Historical warehouse name",
            "Cycle count", status, time, factory.User.Id,
            submitted ? time.AddMinutes(2) : null, submitted ? Guid.NewGuid() : null,
            reviewed ? time.AddMinutes(3) : null, reviewed ? Guid.NewGuid() : null, reviewed ? "Independent review" : null,
            applied ? time.AddMinutes(4) : null, applied ? Guid.NewGuid() : null, Guid.NewGuid(),
            [new StockCountLineDto(Guid.NewGuid(), Guid.NewGuid(), factory.Product.Id, "HISTORICAL-SKU", "Historical product name",
                10, 8, "123", time.AddMinutes(1), Guid.NewGuid(), "Shelf checked", applied ? Guid.NewGuid() : null),
             new StockCountLineDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "OTHER", "Other product",
                5, 5, "456", time.AddMinutes(1), Guid.NewGuid(), "Matched baseline", null)]);
    }

    private static async Task<JsonElement> AssertProblem(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem;
    }
}
