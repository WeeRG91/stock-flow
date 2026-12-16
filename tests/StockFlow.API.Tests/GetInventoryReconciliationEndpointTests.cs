using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Authorization;
using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation;

namespace StockFlow.API.Tests;

public sealed class GetInventoryReconciliationEndpointTests
{
    private const string Endpoint = "/api/inventory/reconciliation";

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData(StockFlowRoles.Viewer)]
    public async Task Get_ReadRolesReceiveBalancesAggregatesAndPagination(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        var item = Sample(factory);
        factory.ReconciliationReader.Items = [item];
        factory.ReconciliationReader.TotalCount = 5;
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint + "?pageNumber=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<GetInventoryReconciliationResult>();
        Assert.NotNull(result);
        Assert.Equal(item, Assert.Single(result.Items));
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(1, result.PageSize);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(new GetInventoryReconciliationQuery(2, 1), factory.ReconciliationReader.Query);
        Assert.Equal(1, factory.ReconciliationReader.Calls);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task Get_ForwardsOptionalCatalogFilters(bool productFilter, bool warehouseFilter)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        Guid? product = productFilter ? Guid.NewGuid() : null;
        Guid? warehouse = warehouseFilter ? Guid.NewGuid() : null;
        var url = Endpoint + "?pageNumber=1&pageSize=20";
        if (product.HasValue) url += $"&productId={product}";
        if (warehouse.HasValue) url += $"&warehouseId={warehouse}";

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new GetInventoryReconciliationQuery(1, 20, product, warehouse), factory.ReconciliationReader.Query);
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageNumber=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=abc")]
    [InlineData("pageSize=abc")]
    [InlineData("pageNumber=2147483647&pageSize=100")]
    [InlineData("productId=not-a-guid")]
    [InlineData("productId=00000000-0000-0000-0000-000000000000")]
    [InlineData("warehouseId=not-a-guid")]
    [InlineData("warehouseId=00000000-0000-0000-0000-000000000000")]
    public async Task Get_InvalidInputsReturnValidationProblemWithoutReading(string parameters)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync($"{Endpoint}?{parameters}");
        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").EnumerateObject().Any());
        Assert.Equal(0, factory.ReconciliationReader.Calls);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }

    [Theory]
    [InlineData(false, "Administrator", HttpStatusCode.Unauthorized)]
    [InlineData(true, "UnknownRole", HttpStatusCode.Forbidden)]
    [InlineData(true, "", HttpStatusCode.Forbidden)]
    public async Task Get_EnforcesAuthenticationAndAuthorization(bool authenticated, string role, HttpStatusCode status)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.IsAuthenticated = authenticated;
        factory.User.Roles = role.Length == 0 ? [] : [role];
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint);
        await AssertProblem(response, status);
        Assert.Equal(0, factory.ReconciliationReader.Calls);
    }

    [Theory]
    [InlineData(10L, 3L, 100L, ReconciliationStatus.Match)]
    [InlineData(8L, 3L, 100L, ReconciliationStatus.Mismatch)]
    [InlineData(12L, 0L, 0L, ReconciliationStatus.Mismatch)]
    [InlineData(4000000000L, 5000000000L, -3000000000L, ReconciliationStatus.Mismatch)]
    public async Task Get_SerializesCalculatedValuesAndEvidenceLimitations(long active, long count,
        long movementChange, ReconciliationStatus expected)
    {
        using var factory = new StockFlowApiFactory();
        factory.ReconciliationReader.Items = [Sample(factory) with
        {
            ActiveReservationQuantity = active, RecordedMovementCount = count,
            RecordedMovementQuantityChange = movementChange
        }];
        factory.ReconciliationReader.TotalCount = 1;
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var row = json.GetProperty("items")[0];

        Assert.Equal(90L, row.GetProperty("quantityAvailable").GetInt64());
        Assert.Equal(active, row.GetProperty("activeReservationQuantity").GetInt64());
        Assert.Equal(10L - active, row.GetProperty("reservationDifference").GetInt64());
        Assert.Equal((int)expected, row.GetProperty("reservationStatus").GetInt32());
        Assert.Equal((int)ReconciliationStatus.InsufficientEvidence, row.GetProperty("movementHistoryStatus").GetInt32());
        Assert.Equal(count, row.GetProperty("recordedMovementCount").GetInt64());
        Assert.Equal(movementChange, row.GetProperty("recordedMovementQuantityChange").GetInt64());
    }

    [Fact]
    public async Task Get_EmptyResultsReturnSuccessfulPage()
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        var result = await client.GetFromJsonAsync<GetInventoryReconciliationResult>(Endpoint);
        Assert.NotNull(result);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(1, result.PageNumber);
        Assert.Equal(20, result.PageSize);
    }

    [Fact]
    public async Task Get_UnexpectedFailureReturnsSafeProblem()
    {
        using var factory = new StockFlowApiFactory();
        const string privateDetail = "Private reconciliation connection information";
        factory.ReconciliationReader.Failure = new InvalidOperationException(privateDetail);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint);
        var problem = await AssertProblem(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
    }

    [Fact]
    public void Handler_ResolvesWithScopedLifetimeAndFakeReader()
    {
        using var factory = new StockFlowApiFactory();
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();
        var handler = first.ServiceProvider.GetRequiredService<GetInventoryReconciliationQueryHandler>();
        Assert.Same(handler, first.ServiceProvider.GetRequiredService<GetInventoryReconciliationQueryHandler>());
        Assert.NotSame(handler, second.ServiceProvider.GetRequiredService<GetInventoryReconciliationQueryHandler>());
        Assert.Same(factory.ReconciliationReader, first.ServiceProvider.GetRequiredService<IInventoryReconciliationReadService>());
    }

    private static InventoryReconciliationDto Sample(StockFlowApiFactory factory) => new(
        Guid.NewGuid(), factory.Product.Id, factory.Product.Name, factory.Product.Sku,
        factory.Warehouse.Id, factory.Warehouse.Name, factory.Warehouse.Code, 100, 10, 10, 3, 100);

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
