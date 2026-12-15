using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.API.Tests.Fakes;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.ApplyStockCount;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class ApplyStockCountEndpointTests
{
    [Theory]
    [InlineData(97)]
    [InlineData(105)]
    [InlineData(100)]
    public async Task Apply_ReturnsBalancesAndMovementIdsAndNotifiesAfterFakeSave(int counted)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved, counted: counted);
        var line = Assert.Single(scenario.Count.Lines);
        scenario.Factory.NotificationClient.OnSend = () =>
        {
            Assert.Equal(1, scenario.Factory.StockCounts.ApplicationSaveCallCount);
            Assert.Single(scenario.Factory.StockCounts.SavedCounts);
            Assert.Empty(scenario.Inventory.PendingMovements);
        };
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<ApplyStockCountResult>();
        Assert.NotNull(result);
        Assert.Equal(scenario.Count.Id, result.StockCountId);
        Assert.Equal(StockCountStatus.Applied, result.Status);
        Assert.Equal(scenario.Factory.OccurredAt, result.AppliedAt);
        Assert.Equal(scenario.Factory.User.Id, result.AppliedByUserId);
        var balance = Assert.Single(result.Lines);
        Assert.Equal(line.Id, balance.StockCountLineId);
        Assert.Equal(scenario.Inventory.Id, balance.InventoryId);
        Assert.Equal(counted - 100, balance.QuantityChange);
        Assert.Equal(counted, balance.QuantityOnHand);
        Assert.Equal(30, balance.QuantityReserved);
        Assert.Equal(counted - 30, balance.QuantityAvailable);
        Assert.Same(scenario.Inventory, Assert.Single(scenario.Factory.StockCounts.AppliedInventories));
        if (counted == 100)
        {
            Assert.Null(balance.StockMovementId);
            Assert.Empty(scenario.Factory.StockCounts.AppliedMovements);
        }
        else
        {
            var movement = Assert.Single(scenario.Factory.StockCounts.AppliedMovements);
            Assert.Equal(movement.Id, balance.StockMovementId);
            Assert.Equal(StockMovementType.Adjustment, movement.Type);
            Assert.Equal(counted - 100, movement.QuantityChange);
            Assert.Equal(scenario.Count.Id, movement.StockCountId);
            Assert.Equal(line.Id, movement.StockCountLineId);
            Assert.Equal(result.AppliedAt, movement.OccurredAt);
        }
        Assert.Same(line, Assert.Single(scenario.Count.Lines));
        Assert.Empty(scenario.Inventory.PendingMovements);
        Assert.Equal(0, scenario.Factory.Inventories.SaveCallCount);
        Assert.Equal(1, scenario.Factory.NotificationClient.SendCallCount);
        Assert.Equal("InventoryChanged", scenario.Factory.NotificationClient.LastMethod);
    }

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    public async Task Apply_AllowedRolesCanApply(string role)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        scenario.Factory.User.Roles = [role];
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_CounterOrSubmitterMayExecuteAnIndependentlyApprovedCount(bool counter)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved,
            counterIsCurrentUser: counter, submitterIsCurrentUser: !counter);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Apply_OnlyApprovedCountsCanBeApplied(StockCountStatus status)
    {
        using var scenario = new StockCountReviewScenario(status);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(status, scenario.Count.Status);
        AssertNoSaveOrNotification(scenario);
        scenario.AssertInventoryUnchanged();
    }

    [Theory]
    [InlineData("countVersion")]
    [InlineData("inventoryVersion")]
    [InlineData("quantity")]
    public async Task Apply_StaleCountOrInventoryReturns409BeforeAdjustment(string stale)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        var request = Request(scenario);
        if (stale == "countVersion") request["ExpectedVersion"] = Guid.NewGuid();
        if (stale == "inventoryVersion") scenario.Factory.Inventories.InventoryVersion = "999";
        if (stale == "quantity") scenario.Inventory.ReceiveStock(1, "Later receipt", scenario.Factory.OccurredAt);
        var originalQuantity = scenario.Inventory.QuantityOnHand;
        var originalMovements = scenario.Inventory.PendingMovements.ToArray();
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), request);

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(StockCountStatus.Approved, scenario.Count.Status);
        Assert.Equal(originalQuantity, scenario.Inventory.QuantityOnHand);
        Assert.Equal(originalMovements, scenario.Inventory.PendingMovements.ToArray());
        AssertNoSaveOrNotification(scenario);
    }

    [Theory]
    [InlineData("count")]
    [InlineData("warehouse")]
    [InlineData("inventory")]
    [InlineData("product")]
    public async Task Apply_MissingResourcesReturn404(string missing)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        if (missing == "warehouse") scenario.Factory.Warehouses.Warehouse = null;
        if (missing == "inventory") scenario.Factory.Inventories.Inventory = null;
        if (missing == "product") scenario.Factory.Products.Product = null;
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        var url = missing == "count" ? $"/api/stock-counts/{Guid.NewGuid()}/apply" : scenario.Url("apply");
        using var response = await client.PostAsJsonAsync(url, Request(scenario));
        await AssertProblem(response, HttpStatusCode.NotFound);
        AssertNoSaveOrNotification(scenario);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_InactiveProductOrWarehouseReturns409(bool product)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        if (product) scenario.Factory.Product.Deactivate();
        else scenario.Factory.Warehouse.Deactivate();
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(response, HttpStatusCode.Conflict);
        AssertNoSaveOrNotification(scenario);
        scenario.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Apply_CannotReduceStockBelowReservations()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved, counted: 29);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(StockCountStatus.Approved, scenario.Count.Status);
        AssertNoSaveOrNotification(scenario);
        scenario.AssertInventoryUnchanged();
    }

    [Theory]
    [InlineData("emptyCount")]
    [InlineData("malformedCount")]
    [InlineData("missingVersion")]
    [InlineData("nullVersion")]
    [InlineData("emptyVersion")]
    [InlineData("malformedVersion")]
    public async Task Apply_InvalidRequestDoesNotReadOrSave(string invalid)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        var request = Request(scenario);
        if (invalid == "missingVersion") request.Clear();
        if (invalid == "nullVersion") request["ExpectedVersion"] = null;
        if (invalid == "emptyVersion") request["ExpectedVersion"] = Guid.Empty;
        if (invalid == "malformedVersion") request["ExpectedVersion"] = "bad-id";
        var url = invalid switch
        {
            "emptyCount" => $"/api/stock-counts/{Guid.Empty}/apply",
            "malformedCount" => "/api/stock-counts/bad-id/apply",
            _ => scenario.Url("apply")
        };
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(url, request);
        if (invalid == "malformedCount") Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        else await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, scenario.Factory.StockCounts.GetCallCount);
        AssertNoSaveOrNotification(scenario);
    }

    [Theory]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Apply_WithoutApplyCapabilityIsForbidden(string role)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        scenario.Factory.User.Roles = [role];
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal(0, scenario.Factory.StockCounts.GetCallCount);
        AssertNoSaveOrNotification(scenario);
    }

    [Fact]
    public async Task Apply_AnonymousRequestIsUnauthorized()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        scenario.Factory.User.IsAuthenticated = false;
        using var client = scenario.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        AssertNoSaveOrNotification(scenario);
    }

    [Fact]
    public async Task Apply_RequiresAntiforgeryToken()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        using var client = scenario.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, scenario.Factory.StockCounts.GetCallCount);
        AssertNoSaveOrNotification(scenario);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Apply_FailedPersistenceDoesNotAcknowledgeMovementsOrNotify(bool conflict)
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        const string privateDetail = "Private persistence details";
        scenario.Factory.StockCounts.SaveException = conflict
            ? new StockCountConflictException(scenario.Count.Id, "An inventory changed.")
            : new InvalidOperationException(privateDetail);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        var problem = await AssertProblem(response, conflict ? HttpStatusCode.Conflict : HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        Assert.Equal(1, scenario.Factory.StockCounts.ApplicationSaveCallCount);
        Assert.Empty(scenario.Factory.StockCounts.SavedCounts);
        Assert.Single(scenario.Inventory.PendingMovements);
        Assert.Equal(0, scenario.Factory.NotificationClient.SendCallCount);
        // The in-memory objects have changed; the failed request's persistence scope must be discarded.
    }

    [Fact]
    public async Task Apply_NotificationFailureDoesNotTurnSuccessfulSaveIntoHttpFailure()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        scenario.Factory.NotificationClient.SendException = new InvalidOperationException("Simulated delivery failure");
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Single(scenario.Factory.StockCounts.SavedCounts);
        Assert.Empty(scenario.Inventory.PendingMovements);
        Assert.Equal(1, scenario.Factory.NotificationClient.SendCallCount);
    }

    [Fact]
    public async Task Apply_RepeatingRequestDoesNotCreateAnotherMovementOrNotification()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var first = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var repeated = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(repeated, HttpStatusCode.Conflict);
        Assert.Equal(1, scenario.Factory.StockCounts.ApplicationSaveCallCount);
        Assert.Single(scenario.Factory.StockCounts.AppliedMovements);
        Assert.Equal(1, scenario.Factory.NotificationClient.SendCallCount);
    }

    [Fact]
    public async Task Apply_ClientCannotOverrideActorTimestampOrCountedQuantity()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        var request = Request(scenario);
        request["AppliedByUserId"] = Guid.NewGuid();
        request["AppliedAt"] = scenario.Factory.OccurredAt.AddYears(-1);
        request["CountedQuantity"] = 9999;
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(scenario.Factory.User.Id, scenario.Count.AppliedByUserId);
        Assert.Equal(scenario.Factory.OccurredAt, scenario.Count.AppliedAt);
        Assert.Equal(97, scenario.Inventory.QuantityOnHand);
    }

    [Fact]
    public async Task Apply_UnrelatedPendingMovementsRejectScopeWithoutSaving()
    {
        using var scenario = new StockCountReviewScenario(StockCountStatus.Approved);
        scenario.Inventory.ReceiveStock(1, "Unrelated receipt", scenario.Factory.OccurredAt);
        scenario.Inventory.RemoveStock(1, "Unrelated removal", scenario.Factory.OccurredAt);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("apply"), Request(scenario));
        await AssertProblem(response, HttpStatusCode.InternalServerError);
        AssertNoSaveOrNotification(scenario);
        Assert.Equal(StockCountStatus.Approved, scenario.Count.Status);
        Assert.Equal(2, scenario.Inventory.PendingMovements.Count);
    }

    private static Dictionary<string, object?> Request(StockCountReviewScenario scenario) => new()
    {
        ["ExpectedVersion"] = scenario.Version
    };

    private static void AssertNoSaveOrNotification(StockCountReviewScenario scenario)
    {
        Assert.Equal(0, scenario.Factory.StockCounts.ApplicationSaveCallCount);
        Assert.Empty(scenario.Factory.StockCounts.SavedCounts);
        Assert.Equal(0, scenario.Factory.Inventories.SaveCallCount);
        Assert.Equal(0, scenario.Factory.NotificationClient.SendCallCount);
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
