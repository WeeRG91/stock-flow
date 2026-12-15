using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using StockFlow.Application.Authorization;
using StockFlow.Application.StockCounts.GetStockCountInventorySnapshot;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.API.Tests;

public sealed class GetStockCountInventorySnapshotEndpointTests
{
    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    public async Task Snapshot_ManageRolesReceiveUncachedBaselineWithoutMutations(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        var (count, inventory, version) = Prepare(factory);
        using var client = factory.CreateClient(); // GET needs no antiforgery token.

        using var response = await client.GetAsync(Url(count.Id, inventory.Id));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var result = await response.Content.ReadFromJsonAsync<GetStockCountInventorySnapshotResult>();
        Assert.NotNull(result);
        Assert.Equal(count.Id, result.StockCountId);
        Assert.Equal(version, result.StockCountVersion);
        Assert.Equal(inventory.Id, result.InventoryId);
        Assert.Equal(factory.Product.Id, result.ProductId);
        Assert.Equal(factory.Product.Sku, result.ProductSku);
        Assert.Equal(factory.Product.Name, result.ProductName);
        Assert.Equal(factory.Warehouse.Id, result.WarehouseId);
        Assert.Equal(100, result.QuantityOnHand);
        Assert.Equal(30, result.QuantityReserved);
        Assert.Equal("4294967295", result.InventoryVersion);
        Assert.Empty(count.Lines);
        Assert.Equal(100, inventory.QuantityOnHand);
        Assert.Equal(30, inventory.QuantityReserved);
        Assert.Empty(inventory.PendingMovements);
        AssertNoSave(factory);
    }

    [Theory]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Snapshot_ReadPermissionAloneCannotObtainCountingBaseline(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        var (count, inventory, _) = Prepare(factory);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(count.Id, inventory.Id));

        await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal(0, factory.StockCounts.GetCallCount);
        Assert.Equal(0, factory.Inventories.GetCallCount);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Snapshot_AnonymousUserCannotRead()
    {
        using var factory = new StockFlowApiFactory();
        factory.User.IsAuthenticated = false;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(Guid.NewGuid(), Guid.NewGuid()));

        await AssertProblem(response, HttpStatusCode.Unauthorized);
        Assert.Equal(0, factory.StockCounts.GetCallCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_EmptyIdentifierRejectedBeforeLookup(bool countId)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(countId ? Guid.Empty : Guid.NewGuid(),
            countId ? Guid.NewGuid() : Guid.Empty));

        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").TryGetProperty(countId ? "StockCountId" : "InventoryId", out _));
        Assert.Equal(0, factory.StockCounts.GetCallCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_MalformedIdentifierDoesNotMatchRoute(bool countId)
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient();
        var url = $"/api/stock-counts/{(countId ? "bad-id" : Guid.NewGuid().ToString())}/inventory/{(countId ? Guid.NewGuid().ToString() : "bad-id")}/snapshot";

        using var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, factory.StockCounts.GetCallCount);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("inventory")]
    [InlineData("warehouse")]
    [InlineData("product")]
    public async Task Snapshot_MissingResourcesReturn404(string missing)
    {
        using var factory = new StockFlowApiFactory();
        var (count, inventory, _) = Prepare(factory);
        if (missing == "inventory") factory.Inventories.Inventory = null;
        if (missing == "warehouse") factory.Warehouses.Warehouse = null;
        if (missing == "product") factory.Products.Product = null;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(missing == "count" ? Guid.NewGuid() : count.Id, inventory.Id));

        await AssertProblem(response, HttpStatusCode.NotFound);
        AssertNoSave(factory);
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Snapshot_NonDraftCountReturns409BeforeInventoryLookup(StockCountStatus status)
    {
        using var factory = new StockFlowApiFactory();
        var (count, inventory, _) = Prepare(factory);
        count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "OTHER", "Other product", 5, 5,
            "1", factory.OccurredAt, Guid.NewGuid(), "Counted");
        count.Submit(factory.OccurredAt, Guid.NewGuid());
        if (status is StockCountStatus.Approved or StockCountStatus.Applied)
            count.Approve(factory.OccurredAt, Guid.NewGuid(), "Reviewed");
        if (status == StockCountStatus.Rejected)
            count.Reject(factory.OccurredAt, Guid.NewGuid(), "Recount");
        if (status == StockCountStatus.Applied)
            count.MarkApplied(factory.OccurredAt, Guid.NewGuid());
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(count.Id, inventory.Id));

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(0, factory.Inventories.GetCallCount);
        AssertNoSave(factory);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_InactiveProductOrWarehouseReturns409(bool product)
    {
        using var factory = new StockFlowApiFactory();
        var (count, inventory, _) = Prepare(factory);
        if (product) factory.Product.Deactivate();
        else factory.Warehouse.Deactivate();
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(count.Id, inventory.Id));

        await AssertProblem(response, HttpStatusCode.Conflict);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Snapshot_InventoryFromAnotherWarehouseReturns400()
    {
        using var factory = new StockFlowApiFactory();
        var (count, _, _) = Prepare(factory);
        var foreign = new InventoryEntity(factory.Product.Id, Guid.NewGuid());
        factory.Inventories.Inventory = foreign;
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(count.Id, foreign.Id));

        await AssertProblem(response, HttpStatusCode.BadRequest);
        AssertNoSave(factory);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Snapshot_DuplicateInventoryOrProductReturns409(bool sameInventory)
    {
        using var factory = new StockFlowApiFactory();
        var (count, inventory, _) = Prepare(factory);
        count.AddLine(sameInventory ? inventory.Id : Guid.NewGuid(), factory.Product.Id,
            factory.Product.Sku, factory.Product.Name, 100, 97, "123", factory.OccurredAt, Guid.NewGuid(), "Counted");
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(count.Id, inventory.Id));

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Single(count.Lines);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Snapshot_UnexpectedFailureReturnsSafe500()
    {
        using var factory = new StockFlowApiFactory();
        const string privateDetail = "Private connection information";
        factory.StockCounts.ReadException = new InvalidOperationException(privateDetail);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(Url(Guid.NewGuid(), Guid.NewGuid()));

        var problem = await AssertProblem(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        AssertNoSave(factory);
    }

    private static (StockCount Count, InventoryEntity Inventory, Guid Version) Prepare(StockFlowApiFactory factory)
    {
        var count = new StockCount(factory.Warehouse.Id, factory.Warehouse.Code, factory.Warehouse.Name,
            "Cycle count", factory.OccurredAt.AddMinutes(-10), factory.User.Id);
        var version = Guid.NewGuid();
        factory.StockCounts.Add(count, version);
        var inventory = new InventoryEntity(factory.Product.Id, factory.Warehouse.Id);
        inventory.ReceiveStock(100, "Initial receipt", factory.OccurredAt.AddHours(-1));
        inventory.AcknowledgePersistedMovements(inventory.PendingMovements.Select(x => x.Id).ToArray());
        inventory.ReserveStock(30);
        factory.Inventories.Inventory = inventory;
        factory.Inventories.InventoryVersion = "4294967295";
        return (count, inventory, version);
    }

    private static string Url(Guid count, Guid inventory) => $"/api/stock-counts/{count}/inventory/{inventory}/snapshot";

    private static void AssertNoSave(StockFlowApiFactory factory)
    {
        Assert.Equal(0, factory.StockCounts.DraftSaveCallCount);
        Assert.Empty(factory.StockCounts.SavedCounts);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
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
