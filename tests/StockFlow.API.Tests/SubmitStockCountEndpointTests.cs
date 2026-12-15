using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.API.Tests;

public sealed class SubmitStockCountEndpointTests
{
    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    public async Task Submit_AllowedRolesRecordSubmissionWithoutChangingStock(string role)
    {
        using var fixture = new Fixture();
        fixture.Factory.User.Roles = [role];
        var line = Assert.Single(fixture.Count.Lines);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync());
        Assert.Equal(StockCountStatus.Submitted, fixture.Count.Status);
        Assert.Equal(fixture.Factory.User.Id, fixture.Count.SubmittedByUserId);
        Assert.Equal(fixture.Factory.OccurredAt, fixture.Count.SubmittedAt);
        Assert.Null(fixture.Count.ReviewedAt);
        Assert.Null(fixture.Count.AppliedAt);
        Assert.Same(line, Assert.Single(fixture.Count.Lines));
        Assert.Same(fixture.Count, Assert.Single(fixture.Factory.StockCounts.SavedCounts));
        Assert.Equal(1, fixture.Factory.StockCounts.SubmissionSaveCallCount);
        Assert.Equal(0, fixture.Factory.StockCounts.DraftSaveCallCount);
        fixture.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_ZeroObservedQuantityBelowReservationsIsAllowedAtReviewStage()
    {
        using var fixture = new Fixture(counted: 0);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, Assert.Single(fixture.Count.Lines).CountedQuantity);
        fixture.AssertInventoryUnchanged();
    }

    [Theory]
    [InlineData("countVersion")]
    [InlineData("inventoryVersion")]
    [InlineData("quantity")]
    public async Task Submit_StaleCountOrInventoryReturns409WithoutTransition(string stale)
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        if (stale == "countVersion") request["ExpectedVersion"] = Guid.NewGuid();
        if (stale == "inventoryVersion") fixture.Factory.Inventories.InventoryVersion = "124";
        if (stale == "quantity")
        {
            fixture.Inventory.ReceiveStock(1, "Concurrent receipt", fixture.Factory.OccurredAt);
            fixture.Inventory.AcknowledgePersistedMovements(fixture.Inventory.PendingMovements.Select(x => x.Id).ToArray());
        }
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, request);

        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(StockCountStatus.Draft, fixture.Count.Status);
        Assert.Null(fixture.Count.SubmittedAt);
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Submit_EmptyCountReturns409()
    {
        using var fixture = new Fixture();
        fixture.Count.RemoveLine(fixture.Count.Lines[0].Id);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.Conflict);
        Assert.Equal(StockCountStatus.Draft, fixture.Count.Status);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Submit_NonDraftCountCannotBeResubmitted(StockCountStatus status)
    {
        using var fixture = new Fixture();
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
        Assert.Equal(status, fixture.Count.Status);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Submit_MissingCountOrInventoryReturns404(bool count)
    {
        using var fixture = new Fixture();
        if (!count) fixture.Factory.Inventories.Inventory = null;
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        var url = count ? $"/api/stock-counts/{Guid.NewGuid()}/submit" : fixture.Url;
        using var response = await client.PostAsJsonAsync(url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Equal(StockCountStatus.Draft, fixture.Count.Status);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData("emptyCount")]
    [InlineData("malformedCount")]
    [InlineData("missingVersion")]
    [InlineData("nullVersion")]
    [InlineData("emptyVersion")]
    [InlineData("malformedVersion")]
    public async Task Submit_InvalidRequestDoesNotReadOrSave(string invalid)
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        if (invalid == "missingVersion") request.Clear();
        if (invalid == "nullVersion") request["ExpectedVersion"] = null;
        if (invalid == "emptyVersion") request["ExpectedVersion"] = Guid.Empty;
        if (invalid == "malformedVersion") request["ExpectedVersion"] = "bad-id";
        var url = invalid switch
        {
            "emptyCount" => $"/api/stock-counts/{Guid.Empty}/submit",
            "malformedCount" => "/api/stock-counts/bad-id/submit",
            _ => fixture.Url
        };
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(url, request);

        if (invalid == "malformedCount") Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        else await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, fixture.Factory.StockCounts.GetCallCount);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Submit_WithoutSubmitCapabilityIsForbidden(string role)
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
    public async Task Submit_AnonymousRequestIsUnauthorized()
    {
        using var fixture = new Fixture();
        fixture.Factory.User.IsAuthenticated = false;
        using var client = fixture.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Submit_RequiresAntiforgeryToken()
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
    [InlineData(true)]
    [InlineData(false)]
    public async Task Submit_SaveFailureReturnsConflictOrSafe500(bool conflict)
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
        Assert.Equal(1, fixture.Factory.StockCounts.SubmissionSaveCallCount);
        Assert.Empty(fixture.Factory.StockCounts.SavedCounts);
        fixture.AssertInventoryUnchanged();
    }

    [Fact]
    public async Task Submit_ClientCannotOverrideSubmitterOrTimestamp()
    {
        using var fixture = new Fixture();
        var request = fixture.Request();
        request["SubmittedByUserId"] = Guid.NewGuid();
        request["SubmittedAt"] = fixture.Factory.OccurredAt.AddYears(-1);
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(fixture.Url, request);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(fixture.Factory.User.Id, fixture.Count.SubmittedByUserId);
        Assert.Equal(fixture.Factory.OccurredAt, fixture.Count.SubmittedAt);
    }

    [Fact]
    public async Task Submit_RepeatedRequestDoesNotSaveAgain()
    {
        using var fixture = new Fixture();
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var first = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var repeated = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        await AssertProblem(repeated, HttpStatusCode.Conflict);
        Assert.Equal(1, fixture.Factory.StockCounts.SubmissionSaveCallCount);
    }

    private sealed class Fixture : IDisposable
    {
        public StockFlowApiFactory Factory { get; } = new();
        public StockCount Count { get; }
        public InventoryEntity Inventory { get; }
        public Guid Version { get; } = Guid.NewGuid();
        public string Url => $"/api/stock-counts/{Count.Id}/submit";
        public Fixture(int counted = 97)
        {
            Count = new StockCount(Factory.Warehouse.Id, Factory.Warehouse.Code, Factory.Warehouse.Name,
                "Cycle count", Factory.OccurredAt.AddMinutes(-10), Factory.User.Id);
            Inventory = new InventoryEntity(Factory.Product.Id, Factory.Warehouse.Id);
            Inventory.ReceiveStock(100, "Initial receipt", Factory.OccurredAt.AddHours(-1));
            Inventory.AcknowledgePersistedMovements(Inventory.PendingMovements.Select(x => x.Id).ToArray());
            Inventory.ReserveStock(30);
            Factory.Inventories.Inventory = Inventory;
            Factory.Inventories.InventoryVersion = "123";
            Count.AddLine(Inventory.Id, Inventory.ProductId, Factory.Product.Sku, Factory.Product.Name,
                100, counted, "123", Factory.OccurredAt.AddMinutes(-1), Guid.NewGuid(), "Counted");
            Factory.StockCounts.Add(Count, Version);
        }
        public Dictionary<string, object?> Request() => new() { ["ExpectedVersion"] = Version };
        public void AssertInventoryUnchanged()
        {
            Assert.Equal(100, Inventory.QuantityOnHand);
            Assert.Equal(30, Inventory.QuantityReserved);
            Assert.Empty(Inventory.PendingMovements);
            Assert.Equal(0, Factory.Inventories.SaveCallCount);
        }
        public void AssertNoSave()
        {
            Assert.Equal(0, Factory.StockCounts.SubmissionSaveCallCount);
            Assert.Equal(0, Factory.StockCounts.DraftSaveCallCount);
            Assert.Empty(Factory.StockCounts.SavedCounts);
            Assert.Equal(0, Factory.Inventories.SaveCallCount);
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
