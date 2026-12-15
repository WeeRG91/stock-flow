using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class RemoveStockCountLineEndpointTests
{
    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    public async Task Remove_ManageRolesRemoveOnlySelectedObservation(string role)
    {
        using var fixture = new Fixture();
        fixture.Factory.User.Roles = [role];
        var retained = fixture.Count.Lines[1];
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("", await response.Content.ReadAsStringAsync());
        Assert.Same(retained, Assert.Single(fixture.Count.Lines));
        Assert.Equal(StockCountStatus.Draft, fixture.Count.Status);
        Assert.Same(fixture.Count, Assert.Single(fixture.Factory.StockCounts.SavedCounts));
        Assert.Equal(1, fixture.Factory.StockCounts.DraftSaveCallCount);
        var updated = await fixture.Factory.StockCounts.GetByIdAsync(fixture.Count.Id);
        Assert.NotNull(updated);
        Assert.NotEqual(fixture.Version, updated.Value.Version);
        fixture.AssertNoInventoryAccess();
    }

    [Theory]
    [InlineData("emptyCount")]
    [InlineData("emptyLine")]
    [InlineData("malformedCount")]
    [InlineData("malformedLine")]
    [InlineData("missingVersion")]
    [InlineData("nullVersion")]
    [InlineData("emptyVersion")]
    [InlineData("malformedVersion")]
    public async Task Remove_InvalidIdentifiersOrVersionDoNotSave(string invalid)
    {
        using var fixture = new Fixture();
        var countId = invalid switch { "emptyCount" => Guid.Empty.ToString(), "malformedCount" => "bad-id", _ => fixture.Count.Id.ToString() };
        var lineId = invalid switch { "emptyLine" => Guid.Empty.ToString(), "malformedLine" => "bad-id", _ => fixture.LineId.ToString() };
        var request = fixture.Request();
        if (invalid == "missingVersion") request.Clear();
        if (invalid == "nullVersion") request["ExpectedVersion"] = null;
        if (invalid == "emptyVersion") request["ExpectedVersion"] = Guid.Empty;
        if (invalid == "malformedVersion") request["ExpectedVersion"] = "bad-id";
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync($"/api/stock-counts/{countId}/lines/{lineId}/remove", request);

        if (invalid.StartsWith("malformed", StringComparison.Ordinal) && invalid != "malformedVersion")
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        else
            await AssertProblem(response, HttpStatusCode.BadRequest);
        fixture.AssertOriginalLines();
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(StockCountStatus.Submitted)]
    [InlineData(StockCountStatus.Approved)]
    [InlineData(StockCountStatus.Rejected)]
    [InlineData(StockCountStatus.Applied)]
    public async Task Remove_NonDraftObservationsRemainProtected(StockCountStatus status)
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
        fixture.AssertOriginalLines();
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Remove_StaleCountVersionReturns409()
    {
        using var fixture = new Fixture();
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, new { ExpectedVersion = Guid.NewGuid() });

        await AssertProblem(response, HttpStatusCode.Conflict);
        fixture.AssertOriginalLines();
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Remove_WithoutManageCapabilityIsForbidden(string role)
    {
        using var fixture = new Fixture();
        fixture.Factory.User.Roles = [role];
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.Forbidden);
        Assert.Equal(0, fixture.Factory.StockCounts.GetCallCount);
        fixture.AssertOriginalLines();
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Remove_AnonymousRequestIsUnauthorized()
    {
        using var fixture = new Fixture();
        fixture.Factory.User.IsAuthenticated = false;
        using var client = fixture.Factory.CreateClient();
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        await AssertProblem(response, HttpStatusCode.Unauthorized);
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData("count")]
    [InlineData("unknownLine")]
    [InlineData("otherCountsLine")]
    public async Task Remove_MissingOrForeignObservationReturns404(string missing)
    {
        using var fixture = new Fixture();
        var other = new StockCount(fixture.Factory.Warehouse.Id, "OTHER", "Other warehouse snapshot", "Other count",
            fixture.Factory.OccurredAt.AddHours(-1), Guid.NewGuid());
        var otherLine = other.AddLine(Guid.NewGuid(), Guid.NewGuid(), "OTHER", "Other product", 5, 5,
            "1", fixture.Factory.OccurredAt, Guid.NewGuid(), "Other count's observation");
        fixture.Factory.StockCounts.Add(other, Guid.NewGuid());
        var countId = missing == "count" ? Guid.NewGuid() : fixture.Count.Id;
        var lineId = missing == "otherCountsLine" ? otherLine : Guid.NewGuid();
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync($"/api/stock-counts/{countId}/lines/{lineId}/remove", fixture.Request());

        await AssertProblem(response, HttpStatusCode.NotFound);
        Assert.Single(other.Lines);
        fixture.AssertOriginalLines();
        fixture.AssertNoSave();
    }

    [Fact]
    public async Task Remove_MissingAntiforgeryTokenDoesNotReadOrSave()
    {
        using var fixture = new Fixture();
        using var client = fixture.Factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });
        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, fixture.Factory.StockCounts.GetCallCount);
        fixture.AssertOriginalLines();
        fixture.AssertNoSave();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Remove_SaveFailureDoesNotReturnSuccess(bool conflict)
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
        fixture.AssertNoInventoryAccess();
    }

    [Fact]
    public async Task Remove_StaleObservationCanBeRemovedWithoutCatalogOrInventoryLookups()
    {
        using var fixture = new Fixture();
        fixture.Factory.Products.Product = null;
        fixture.Factory.Warehouses.Warehouse = null;
        fixture.Factory.Inventories.Inventory = null;
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(fixture.Count.Lines, line => line.Id == fixture.LineId);
        fixture.AssertNoInventoryAccess();
    }

    [Fact]
    public async Task Remove_RepeatingOldRequestDoesNotSaveAgain()
    {
        using var fixture = new Fixture();
        using var client = await fixture.Factory.CreateClientWithAntiforgeryAsync();
        using var first = await client.PostAsJsonAsync(fixture.Url, fixture.Request());
        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);

        using var repeated = await client.PostAsJsonAsync(fixture.Url, fixture.Request());

        await AssertProblem(repeated, HttpStatusCode.Conflict);
        Assert.Equal(1, fixture.Factory.StockCounts.DraftSaveCallCount);
        Assert.Single(fixture.Count.Lines);
    }

    private sealed class Fixture : IDisposable
    {
        public StockFlowApiFactory Factory { get; } = new();
        public StockCount Count { get; }
        public Guid Version { get; } = Guid.NewGuid();
        public Guid LineId { get; }
        public string Url => $"/api/stock-counts/{Count.Id}/lines/{LineId}/remove";
        private readonly StockCountLine[] _originalLines;

        public Fixture()
        {
            Count = new StockCount(Factory.Warehouse.Id, Factory.Warehouse.Code, Factory.Warehouse.Name,
                "Cycle count", Factory.OccurredAt.AddMinutes(-10), Factory.User.Id);
            LineId = Count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "CHAIR", "Chair", 100, 97,
                "old-version", Factory.OccurredAt, Guid.NewGuid(), "Needs recounting");
            Count.AddLine(Guid.NewGuid(), Guid.NewGuid(), "DESK", "Desk", 5, 5,
                "456", Factory.OccurredAt, Guid.NewGuid(), "Retained observation");
            _originalLines = Count.Lines.ToArray();
            Factory.StockCounts.Add(Count, Version);
        }

        public Dictionary<string, object?> Request() => new() { ["ExpectedVersion"] = Version };
        public void AssertOriginalLines() => Assert.Equal(_originalLines, Count.Lines.ToArray());
        public void AssertNoInventoryAccess()
        {
            Assert.Equal(0, Factory.Inventories.GetCallCount);
            Assert.Equal(0, Factory.Inventories.SaveCallCount);
        }
        public void AssertNoSave()
        {
            Assert.Equal(0, Factory.StockCounts.DraftSaveCallCount);
            Assert.Empty(Factory.StockCounts.SavedCounts);
            AssertNoInventoryAccess();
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
