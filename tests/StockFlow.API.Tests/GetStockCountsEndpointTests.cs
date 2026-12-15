using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StockFlow.Application.Authorization;
using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class GetStockCountsEndpointTests
{
    private const string Endpoint = "/api/stock-counts";

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData(StockFlowRoles.Viewer)]
    public async Task List_ReadRolesReceiveSummaryDtosAndPagination(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        var item = new StockCountSummaryDto(Guid.NewGuid(), factory.Warehouse.Id,
            factory.Warehouse.Code, factory.Warehouse.Name, "Cycle count", StockCountStatus.Submitted,
            factory.OccurredAt, 3);
        factory.StockCountReader.Items = [item];
        factory.StockCountReader.TotalCount = 5;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}?pageNumber=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<GetStockCountsResult>();
        Assert.NotNull(result);
        Assert.Equal(item, Assert.Single(result.Items));
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(1, result.PageSize);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(new GetStockCountsQuery(2, 1), factory.StockCountReader.ReceivedQuery);
        Assert.Equal(1, factory.StockCountReader.PageCallCount);
        AssertNoInventoryWrites(factory);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Draft")]
    [InlineData("Submitted")]
    [InlineData("Approved")]
    [InlineData("Rejected")]
    [InlineData("Applied")]
    [InlineData("3")]
    public async Task List_ForwardsStatusWarehouseAndNormalizedSearch(string? status)
    {
        using var factory = new StockFlowApiFactory();
        var warehouse = Guid.NewGuid();
        var url = $"{Endpoint}?warehouseId={warehouse}&search={Uri.EscapeDataString("  Cycle count  ")}";
        if (status is not null) url += $"&status={status}";
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new GetStockCountsQuery(Status: status is null ? null : Enum.Parse<StockCountStatus>(status),
            Search: "Cycle count", WarehouseId: warehouse), factory.StockCountReader.ReceivedQuery);
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageNumber=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=abc")]
    [InlineData("pageSize=abc")]
    [InlineData("pageNumber=2147483647&pageSize=100")]
    [InlineData("status=0")]
    [InlineData("status=99")]
    [InlineData("status=unknown")]
    [InlineData("warehouseId=00000000-0000-0000-0000-000000000000")]
    [InlineData("warehouseId=not-a-guid")]
    public async Task List_InvalidInputsReturnValidationProblemBeforeReading(string parameters)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}?{parameters}");

        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").EnumerateObject().Any());
        Assert.Equal(0, factory.StockCountReader.PageCallCount);
        AssertNoInventoryWrites(factory);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(9, 4)]
    public async Task List_EmptyPageRetainsMetadata(int page, int total)
    {
        using var factory = new StockFlowApiFactory();
        factory.StockCountReader.TotalCount = total;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"{Endpoint}?pageNumber={page}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<GetStockCountsResult>();
        Assert.NotNull(result);
        Assert.Empty(result.Items);
        Assert.Equal(total, result.TotalCount);
        Assert.Equal(page, result.PageNumber);
        Assert.Equal(20, result.PageSize);
    }

    [Theory]
    [InlineData(false, "Administrator", HttpStatusCode.Unauthorized)]
    [InlineData(true, "UnknownRole", HttpStatusCode.Forbidden)]
    [InlineData(true, "", HttpStatusCode.Forbidden)]
    public async Task List_UnauthorizedUsersCannotRead(bool authenticated, string role, HttpStatusCode status)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.IsAuthenticated = authenticated;
        factory.User.Roles = string.IsNullOrEmpty(role) ? [] : [role];
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Endpoint);

        await AssertProblem(response, status);
        Assert.Equal(0, factory.StockCountReader.PageCallCount);
        AssertNoInventoryWrites(factory);
    }

    [Fact]
    public async Task List_UnexpectedReaderFailureReturnsSafeProblem()
    {
        using var factory = new StockFlowApiFactory();
        const string privateDetail = "Private database connection information";
        factory.StockCountReader.ReadException = new InvalidOperationException(privateDetail);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Endpoint);

        var problem = await AssertProblem(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        Assert.Equal(1, factory.StockCountReader.PageCallCount);
    }

    private static void AssertNoInventoryWrites(StockFlowApiFactory factory)
    {
        Assert.Equal(0, factory.Inventories.SaveCallCount);
        Assert.Equal(0, factory.StockCountReader.DetailsCallCount);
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
