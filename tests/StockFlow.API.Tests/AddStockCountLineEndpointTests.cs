using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.AddStockCountLine;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.API.Tests;

public sealed class AddStockCountLineEndpointTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(97)]
    [InlineData(int.MaxValue)]
    public async Task Add_RecordsObservationWithServerBaselineWithoutAdjustingStock(int quantity)
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        request["CountedQuantity"] = quantity;
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<AddStockCountLineResult>();
        Assert.NotNull(result);
        var line = Assert.Single(fixture.Count.Lines);
        Assert.Equal(fixture.Count.Id, result.StockCountId);
        Assert.Equal(line.Id, result.StockCountLineId);
        Assert.Equal(fixture.Inventory.Id, result.InventoryId);
        Assert.Equal(100, result.CapturedQuantityOnHand);
        Assert.Equal(quantity, result.CountedQuantity);
        Assert.Equal(quantity - 100, result.Variance);
        Assert.Equal("123", result.CapturedInventoryVersion);
        Assert.Equal(fixture.Factory.OccurredAt, result.CountedAt);
        Assert.Equal(fixture.Factory.User.Id, result.CountedByUserId);
        Assert.Equal(fixture.Factory.Product.Sku, line.ProductSku);
        Assert.Equal(fixture.Factory.Product.Name, line.ProductName);
        Assert.Equal("Shelf checked", line.Notes);
        Assert.Same(fixture.Count, Assert.Single(fixture.Factory.StockCounts.SavedCounts));
        Assert.Equal(1, fixture.Factory.StockCounts.DraftSaveCallCount);
        Assert.Equal(StockCountStatus.Draft, fixture.Count.Status);
        fixture.AssertInventoryUnchanged();
    }

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    public async Task Add_ManageRolesCanRecordObservations(string role)
    {
        using var fixture = new Fixture();
        fixture.Factory.User.Roles = [role];
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, fixture.Factory.StockCounts.DraftSaveCallCount);
    }

    [Theory]
    [InlineData("ExpectedVersion", "missing")]
    [InlineData("ExpectedVersion", "emptyGuid")]
    [InlineData("ExpectedVersion", "malformed")]
    [InlineData("InventoryId", "missing")]
    [InlineData("InventoryId", "emptyGuid")]
    [InlineData("InventoryId", "malformed")]
    [InlineData("ExpectedInventoryVersion", "missing")]
    [InlineData("ExpectedInventoryVersion", "blank")]
    [InlineData("CountedQuantity", "missing")]
    [InlineData("CountedQuantity", "null")]
    [InlineData("CountedQuantity", "negative")]
    [InlineData("CountedQuantity", "overflow")]
    [InlineData("CountedQuantity", "fraction")]
    [InlineData("Notes", "missing")]
    [InlineData("Notes", "blank")]
    public async Task Add_InvalidJsonOrValidationDoesNotReadOrSave(string field, string invalid)
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        if (invalid == "missing") request.Remove(field);
        else request[field] = invalid switch
        {
            "null" => null,
            "emptyGuid" => Guid.Empty,
            "malformed" => "not-a-guid",
            "negative" => -1,
            "overflow" => (long)int.MaxValue + 1,
            "fraction" => 1.5m,
            _ => " \t "
        };
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, request);

        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").EnumerateObject().Any());
        Assert.Equal(0, fixture.Factory.StockCounts.GetCallCount);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_StaleCountOrInventoryVersionReturns409(bool countVersion)
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        request[countVersion ? "ExpectedVersion" : "ExpectedInventoryVersion"] =
            countVersion ? Guid.NewGuid() : "0123";
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, request);

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Empty(fixture.Count.Lines);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Add_NonDraftCountCannotBeEdited(StockCountStatus status)
    {
        using var fixture = new Fixture();
        fixture.Count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "OTHER", "Other product", 5, 5,
            "1", fixture.Factory.OccurredAt, Guid.NewGuid(), "Already counted");
        fixture.Count.Submit(fixture.Factory.OccurredAt, Guid.NewGuid());
        if (status is StockCountStatus.Approved or StockCountStatus.Applied)
            fixture.Count.Approve(fixture.Factory.OccurredAt, Guid.NewGuid(), "Reviewed");
        if (status == StockCountStatus.Rejected)
            fixture.Count.Reject(fixture.Factory.OccurredAt, Guid.NewGuid(), "Recount");
        if (status == StockCountStatus.Applied)
            fixture.Count.MarkApplied(fixture.Factory.OccurredAt, Guid.NewGuid());
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Single(fixture.Count.Lines);
        Assert.Equal(status, fixture.Count.Status);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData("count")]
    [InlineData("inventory")]
    [InlineData("warehouse")]
    [InlineData("product")]
    public async Task Add_MissingResourceReturns404(string missing)
    {
        using var fixture = new Fixture();
        if (missing == "inventory") fixture.Factory.Inventories.Inventory = null;
        if (missing == "warehouse") fixture.Factory.Warehouses.Warehouse = null;
        if (missing == "product") fixture.Factory.Products.Product = null;
        var url = missing == "count" ? $"/api/stock-counts/{Guid.NewGuid()}/lines" : fixture.Url;
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(url, fixture.Request());

        await AssertProblem(response, HttpStatusCode.NotFound);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_InactiveProductOrWarehouseReturns409(bool product)
    {
        using var fixture = new Fixture();
        if (product) fixture.Factory.Product.Deactivate();
        else fixture.Factory.Warehouse.Deactivate();
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        await AssertProblem(response, HttpStatusCode.Conflict);
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Add_ForeignWarehouseInventoryReturns400()
    {
        using var fixture = new Fixture();
        var foreign = new InventoryEntity(fixture.Factory.Product.Id, Guid.NewGuid());
        fixture.Factory.Inventories.Inventory = foreign;
        var request = fixture.Request();
        request["InventoryId"] = foreign.Id;
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, request);

        await AssertProblem(response, HttpStatusCode.BadRequest);
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Add_DuplicateObservationReturns409WithoutReplacingOriginal()
    {
        using var fixture = new Fixture();
        fixture.Count.AddLine(fixture.Inventory.Id, fixture.Inventory.ProductId, "CHAIR", "Chair", 100, 97,
            "123", fixture.Factory.OccurredAt, Guid.NewGuid(), "Original observation");
        var original = Assert.Single(fixture.Count.Lines);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Same(original, Assert.Single(fixture.Count.Lines));
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Add_MissingAntiforgeryTokenDoesNotReadOrSave()
    {
        using var fixture = new Fixture();
        using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, fixture.Factory.StockCounts.GetCallCount);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Add_WithoutManageCapabilityIsForbidden(string role)
    {
        using var fixture = new Fixture();
        fixture.Factory.User.Roles = [role];
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal(0, fixture.Factory.StockCounts.GetCallCount);
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Add_AnonymousRequestIsUnauthorized()
    {
        using var fixture = new Fixture();
        fixture.Factory.User.IsAuthenticated = false;
        using var client = fixture.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Add_SaveFailureReturnsConflictOrSafe500(bool conflict)
    {
        using var fixture = new Fixture();
        const string privateDetail = "Private persistence details";
        fixture.Factory.StockCounts.SaveException = conflict
            ? new StockCountConflictException(fixture.Count.Id, "The count changed.")
            : new InvalidOperationException(privateDetail);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        var problem = await AssertProblem(response, conflict ? HttpStatusCode.Conflict : HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        Assert.Empty(fixture.Factory.StockCounts.SavedCounts);
        Assert.Equal(1, fixture.Factory.StockCounts.DraftSaveCallCount);
        fixture.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Add_ClientCannotOverrideServerSnapshotAndAttribution()
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        request["CapturedQuantityOnHand"] = 9999;
        request["ProductName"] = "Forged name";
        request["CountedByUserId"] = Guid.NewGuid();
        request["CountedAt"] = fixture.Factory.OccurredAt.AddYears(-1);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var line = Assert.Single(fixture.Count.Lines);
        Assert.Equal(100, line.CapturedQuantityOnHand);
        Assert.Equal(fixture.Factory.Product.Name, line.ProductName);
        Assert.Equal(fixture.Factory.User.Id, line.CountedByUserId);
        Assert.Equal(fixture.Factory.OccurredAt, line.CountedAt);
    }

    private sealed class Fixture : IDisposable
    {
        public StockFlowApiFactory Factory { get; } = new();
        public StockCount Count { get; }
        public InventoryEntity Inventory { get; }
        public Guid Version { get; } = Guid.NewGuid();
        public string Url => $"/api/stock-counts/{Count.Id}/lines";

        public Fixture()
        {
            Count = new StockCount(Factory.Warehouse.Id, Factory.Warehouse.Code, Factory.Warehouse.Name,
                "Cycle count", Factory.OccurredAt.AddMinutes(-10), Factory.User.Id);
            Factory.StockCounts.Add(Count, Version);
            Inventory = new InventoryEntity(Factory.Product.Id, Factory.Warehouse.Id);
            Inventory.ReceiveStock(100, "Initial receipt", Factory.OccurredAt.AddHours(-1));
            Inventory.AcknowledgePersistedMovements(Inventory.PendingMovements.Select(x => x.Id).ToArray());
            Inventory.ReserveStock(30);
            Factory.Inventories.Inventory = Inventory;
            Factory.Inventories.InventoryVersion = "123";
        }

        public Dictionary<string, object?> Request() => new()
        {
            ["ExpectedVersion"] = Version, ["InventoryId"] = Inventory.Id,
            ["ExpectedInventoryVersion"] = "123", ["CountedQuantity"] = 97, ["Notes"] = "  Shelf checked  "
        };

        public void AssertInventoryUnchanged()
        {
            Assert.Equal(100, Inventory.QuantityOnHand);
            Assert.Equal(30, Inventory.QuantityReserved);
            Assert.Empty(Inventory.PendingMovements);
            Assert.Equal(0, Factory.Inventories.SaveCallCount);
        }

        public void AssertNoSave()
        {
            Assert.Equal(0, Factory.StockCounts.DraftSaveCallCount);
            Assert.Empty(Factory.StockCounts.SavedCounts);
            AssertInventoryUnchanged();
        }

        public void Dispose() => Factory.Dispose();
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
