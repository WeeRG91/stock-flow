using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.API.Tests.Fakes;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class RejectStockCountEndpointTests
{
    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    public async Task Reject_IndependentReviewerPreservesObservationsAndRecordsReason(string role)
    {
        using var scenario = new StockCountReviewScenario();
        scenario.Factory.User.Roles = [role];
        var submittedAt = scenario.Count.SubmittedAt;
        var submitter = scenario.Count.SubmittedByUserId;
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync());
        Assert.Equal(StockCountStatus.Rejected, scenario.Count.Status);
        Assert.Equal(scenario.Factory.User.Id, scenario.Count.ReviewedByUserId);
        Assert.Equal(scenario.Factory.OccurredAt, scenario.Count.ReviewedAt);
        Assert.Equal("Independent review", scenario.Count.ReviewReason);
        Assert.Equal(submittedAt, scenario.Count.SubmittedAt);
        Assert.Equal(submitter, scenario.Count.SubmittedByUserId);
        Assert.Null(scenario.Count.AppliedAt);
        Assert.Same(scenario.Count, Assert.Single(scenario.Factory.StockCounts.SavedCounts));
        Assert.Equal(1, scenario.Factory.StockCounts.ReviewSaveCallCount);
        Assert.Equal(0, scenario.Factory.Inventories.GetCallCount);
        scenario.AssertInventoryUnchanged();
    }

    [Theory]
    [InlineData(StockFlowRoles.Administrator, true)]
    [InlineData(StockFlowRoles.Administrator, false)]
    [InlineData(StockFlowRoles.InventoryManager, true)]
    [InlineData(StockFlowRoles.InventoryManager, false)]
    public async Task Reject_ReviewerCannotBeCounterOrSubmitter(string role, bool counter)
    {
        using var scenario = new StockCountReviewScenario(counterIsCurrentUser: counter, submitterIsCurrentUser: !counter);
        scenario.Factory.User.Roles = [role];
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal(StockCountStatus.Submitted, scenario.Count.Status);
        Assert.Null(scenario.Count.ReviewedAt);
        scenario.AssertNoReviewSaved();
    }

    [Theory]
    [InlineData("missingInventory")]
    [InlineData("changedInventoryVersion")]
    [InlineData("changedQuantity")]
    [InlineData("missingCatalog")]
    public async Task Reject_DoesNotRequireCurrentInventoryOrCatalogEligibility(string changed)
    {
        using var scenario = new StockCountReviewScenario();
        if (changed == "missingInventory") scenario.Factory.Inventories.Inventory = null;
        if (changed == "changedInventoryVersion") scenario.Factory.Inventories.InventoryVersion = "999";
        if (changed == "changedQuantity") scenario.Inventory.ReceiveStock(1, "Later receipt", scenario.Factory.OccurredAt);
        if (changed == "missingCatalog")
        {
            scenario.Factory.Products.Product = null;
            scenario.Factory.Warehouses.Warehouse = null;
        }
        var onHand = scenario.Inventory.QuantityOnHand;
        var pendingIds = scenario.Inventory.PendingMovements.Select(movement => movement.Id).ToArray();
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(StockCountStatus.Rejected, scenario.Count.Status);
        Assert.Equal(1, scenario.Factory.StockCounts.ReviewSaveCallCount);
        Assert.Equal(0, scenario.Factory.Inventories.GetCallCount);
        Assert.Equal(0, scenario.Factory.Inventories.SaveCallCount);
        Assert.Equal(onHand, scenario.Inventory.QuantityOnHand);
        Assert.Equal(pendingIds, scenario.Inventory.PendingMovements.Select(movement => movement.Id));
        Assert.Equal(scenario.OriginalLines, scenario.Count.Lines.ToArray());
    }

    [Theory]
    [InlineData(StockCountStatus.Draft)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Reject_OnlySubmittedCountsCanBeRejected(StockCountStatus status)
    {
        using var scenario = new StockCountReviewScenario(status);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(status, scenario.Count.Status);
        scenario.AssertNoReviewSaved();
    }

    [Theory]
    [InlineData("emptyCount")]
    [InlineData("malformedCount")]
    [InlineData("missingVersion")]
    [InlineData("nullVersion")]
    [InlineData("emptyVersion")]
    [InlineData("malformedVersion")]
    [InlineData("missingReason")]
    [InlineData("nullReason")]
    [InlineData("blankReason")]
    public async Task Reject_InvalidRequestDoesNotReadOrSave(string invalid)
    {
        using var scenario = new StockCountReviewScenario();
        var request = scenario.Request();
        if (invalid == "missingVersion") request.Remove("ExpectedVersion");
        if (invalid == "nullVersion") request["ExpectedVersion"] = null;
        if (invalid == "emptyVersion") request["ExpectedVersion"] = Guid.Empty;
        if (invalid == "malformedVersion") request["ExpectedVersion"] = "bad-id";
        if (invalid == "missingReason") request.Remove("Reason");
        if (invalid == "nullReason") request["Reason"] = null;
        if (invalid == "blankReason") request["Reason"] = " \t ";
        var url = invalid switch
        {
            "emptyCount" => $"/api/stock-counts/{Guid.Empty}/reject",
            "malformedCount" => "/api/stock-counts/bad-id/reject",
            _ => scenario.Url("reject")
        };
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(url, request);
        if (invalid == "malformedCount") Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        else await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, scenario.Factory.StockCounts.GetCallCount);
        scenario.AssertNoReviewSaved();
    }

    [Fact]
    public async Task Reject_StaleCountVersionReturns409()
    {
        using var scenario = new StockCountReviewScenario();
        var request = scenario.Request();
        request["ExpectedVersion"] = Guid.NewGuid();
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), request);
        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(StockCountStatus.Submitted, scenario.Count.Status);
        scenario.AssertNoReviewSaved();
    }

    [Fact]
    public async Task Reject_MissingCountReturns404()
    {
        using var scenario = new StockCountReviewScenario();
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync($"/api/stock-counts/{Guid.NewGuid()}/reject", scenario.Request());
        await AssertProblem(response, HttpStatusCode.NotFound);
        scenario.AssertNoReviewSaved();
    }

    [Theory]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Reject_WithoutReviewCapabilityIsForbidden(string role)
    {
        using var scenario = new StockCountReviewScenario();
        scenario.Factory.User.Roles = [role];
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal(0, scenario.Factory.StockCounts.GetCallCount);
        scenario.AssertNoReviewSaved();
    }

    [Fact]
    public async Task Reject_AnonymousRequestIsUnauthorized()
    {
        using var scenario = new StockCountReviewScenario();
        scenario.Factory.User.IsAuthenticated = false;
        using var client = scenario.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        scenario.AssertNoReviewSaved();
    }

    [Fact]
    public async Task Reject_RequiresAntiforgeryToken()
    {
        using var scenario = new StockCountReviewScenario();
        using var client = scenario.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, scenario.Factory.StockCounts.GetCallCount);
        scenario.AssertNoReviewSaved();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reject_SaveFailureDoesNotReturnSuccess(bool conflict)
    {
        using var scenario = new StockCountReviewScenario();
        const string privateDetail = "Private persistence details";
        scenario.Factory.StockCounts.SaveException = conflict
            ? new StockCountConflictException(scenario.Count.Id, "The count changed.")
            : new InvalidOperationException(privateDetail);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        var problem = await AssertProblem(response, conflict ? HttpStatusCode.Conflict : HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        Assert.Equal(1, scenario.Factory.StockCounts.ReviewSaveCallCount);
        Assert.Empty(scenario.Factory.StockCounts.SavedCounts);
        scenario.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Reject_RepeatedRequestDoesNotSaveAgain()
    {
        using var scenario = new StockCountReviewScenario();
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var first = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using var repeated = await client.PostAsJsonAsync(scenario.Url("reject"), scenario.Request());
        await AssertProblem(repeated, HttpStatusCode.Conflict);
        Assert.Equal(1, scenario.Factory.StockCounts.ReviewSaveCallCount);
    }

    [Fact]
    public async Task Reject_ClientCannotOverrideReviewerOrTimestamp()
    {
        using var scenario = new StockCountReviewScenario();
        var request = scenario.Request();
        request["ReviewedByUserId"] = Guid.NewGuid();
        request["ReviewedAt"] = scenario.Factory.OccurredAt.AddYears(-1);
        using var client = await scenario.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(scenario.Url("reject"), request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(scenario.Factory.User.Id, scenario.Count.ReviewedByUserId);
        Assert.Equal(scenario.Factory.OccurredAt, scenario.Count.ReviewedAt);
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
