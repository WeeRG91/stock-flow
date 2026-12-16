using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StockFlow.Application.Authorization;
using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class GetInventoryMovementsEndpointTests
{
    private const string Endpoint = "/api/inventory/movements";

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData(StockFlowRoles.Viewer)]
    public async Task Get_ReadRolesReceiveMovementContractAndPagination(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        var item = new InventoryMovementDto(Guid.NewGuid(), Guid.NewGuid(), factory.Product.Id,
            factory.Product.Name, factory.Product.Sku, factory.Warehouse.Id, factory.Warehouse.Name,
            factory.Warehouse.Code, -1, StockMovementType.Adjustment, "Physical count adjustment",
            factory.OccurredAt, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, null, null, null, null);
        factory.MovementReader.Items = [item];
        factory.MovementReader.TotalCount = 5;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Endpoint + "?pageNumber=2&pageSize=1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<GetInventoryMovementsResult>();
        Assert.NotNull(result);
        Assert.Equal(item, Assert.Single(result.Items));
        Assert.Equal(2, result.PageNumber);
        Assert.Equal(1, result.PageSize);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(new GetInventoryMovementsQuery(2, 1), factory.MovementReader.Query);
        Assert.Equal(1, factory.MovementReader.Calls);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }

    [Theory]
    [InlineData("Receipt", StockMovementType.Receipt)]
    [InlineData("2", StockMovementType.Removal)]
    [InlineData("Adjustment", StockMovementType.Adjustment)]
    public async Task Get_BindsAllFilters(string type, StockMovementType expectedType)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        var product = Guid.NewGuid();
        var warehouse = Guid.NewGuid();
        var from = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        var to = from.AddDays(1);
        using var response = await client.GetAsync($"{Endpoint}?productId={product}&warehouseId={warehouse}" +
            $"&type={type}&from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new GetInventoryMovementsQuery(ProductId: product, WarehouseId: warehouse,
            Type: expectedType, From: from, To: to), factory.MovementReader.Query);
    }

    [Theory]
    [InlineData("pageNumber=0")]
    [InlineData("pageNumber=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("pageNumber=abc")]
    [InlineData("pageNumber=2147483647&pageSize=100")]
    [InlineData("productId=not-a-guid")]
    [InlineData("productId=00000000-0000-0000-0000-000000000000")]
    [InlineData("warehouseId=not-a-guid")]
    [InlineData("warehouseId=00000000-0000-0000-0000-000000000000")]
    [InlineData("type=0")]
    [InlineData("type=99")]
    [InlineData("type=unknown")]
    [InlineData("from=invalid")]
    [InlineData("to=invalid")]
    [InlineData("from=0001-01-01T00:00:00Z")]
    [InlineData("to=0001-01-01T00:00:00Z")]
    [InlineData("from=2026-12-15T00:00:00%2B01:00")]
    [InlineData("to=2026-12-16T00:00:00%2B01:00")]
    [InlineData("from=2026-12-15T00:00:00Z&to=2026-12-15T00:00:00Z")]
    [InlineData("from=2026-12-16T00:00:00Z&to=2026-12-15T00:00:00Z")]
    public async Task Get_InvalidInputsReturnValidationProblemWithoutReading(string parameters)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync($"{Endpoint}?{parameters}");
        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").EnumerateObject().Any());
        Assert.Equal(0, factory.MovementReader.Calls);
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
        Assert.Equal(0, factory.MovementReader.Calls);
    }

    [Fact]
    public async Task Get_EmptyHistoryReturnsSuccessfulEmptyPage()
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<GetInventoryMovementsResult>();
        Assert.NotNull(result);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(1, result.PageNumber);
        Assert.Equal(20, result.PageSize);
    }

    [Fact]
    public async Task Get_HistoricalMovementPreservesUnknownActorAndSource()
    {
        using var factory = new StockFlowApiFactory();
        factory.MovementReader.Items = [new InventoryMovementDto(Guid.NewGuid(), Guid.NewGuid(),
            factory.Product.Id, factory.Product.Name, factory.Product.Sku, factory.Warehouse.Id,
            factory.Warehouse.Name, factory.Warehouse.Code, 5, StockMovementType.Receipt,
            "Manual stock receipt", factory.OccurredAt, null, null, null, null, null, null, null, null)];
        factory.MovementReader.TotalCount = 1;
        using var client = factory.CreateClient();
        var result = await client.GetFromJsonAsync<GetInventoryMovementsResult>(Endpoint);
        var item = Assert.Single(result!.Items);
        Assert.Null(item.ActorUserId);
        Assert.Null(item.StockCountId);
        Assert.Null(item.StockCountLineId);
        Assert.Null(item.GoodsReceiptId);
        Assert.Null(item.PurchaseOrderId);
        Assert.Null(item.TransferId);
        Assert.Null(item.TransferReceiptId);
        Assert.Null(item.StockReservationId);
        Assert.Equal("Manual stock receipt", item.Reason);
    }

    [Theory]
    [InlineData("goodsReceipt")]
    [InlineData("dispatch")]
    [InlineData("transferReceipt")]
    [InlineData("reservation")]
    public async Task Get_SerializesSourceAndParentIdsInResponseContract(string source)
    {
        using var factory = new StockFlowApiFactory();
        var receipt = source is "goodsReceipt" or "transferReceipt";
        var item = new InventoryMovementDto(Guid.NewGuid(), Guid.NewGuid(), factory.Product.Id,
            factory.Product.Name, factory.Product.Sku, factory.Warehouse.Id, factory.Warehouse.Name,
            factory.Warehouse.Code, receipt ? 5 : -5,
            receipt ? StockMovementType.Receipt : StockMovementType.Removal, "Recorded operation",
            factory.OccurredAt, null, null, factory.User.Id,
            source == "goodsReceipt" ? Guid.NewGuid() : null,
            source == "goodsReceipt" ? Guid.NewGuid() : null,
            source is "dispatch" or "transferReceipt" ? Guid.NewGuid() : null,
            source == "transferReceipt" ? Guid.NewGuid() : null,
            source == "reservation" ? Guid.NewGuid() : null);
        factory.MovementReader.Items = [item];
        factory.MovementReader.TotalCount = 1;
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        var result = JsonSerializer.Deserialize<GetInventoryMovementsResult>(body,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        Assert.Equal(item, Assert.Single(result!.Items));
        var json = JsonSerializer.Deserialize<JsonElement>(body);
        var row = json.GetProperty("items")[0];
        foreach (var (name, value) in new (string Name, Guid? Value)[]
        {
            ("goodsReceiptId", item.GoodsReceiptId), ("purchaseOrderId", item.PurchaseOrderId),
            ("transferId", item.TransferId), ("transferReceiptId", item.TransferReceiptId),
            ("stockReservationId", item.StockReservationId)
        })
        {
            var property = row.GetProperty(name);
            if (value.HasValue) Assert.Equal(value.Value, property.GetGuid());
            else Assert.Equal(JsonValueKind.Null, property.ValueKind);
        }
        Assert.Equal(1, factory.MovementReader.Calls);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }

    [Fact]
    public async Task Get_UnexpectedFailureReturnsSafeProblem()
    {
        using var factory = new StockFlowApiFactory();
        const string privateDetail = "Private database credentials";
        factory.MovementReader.Failure = new InvalidOperationException(privateDetail);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(Endpoint);
        var problem = await AssertProblem(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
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
