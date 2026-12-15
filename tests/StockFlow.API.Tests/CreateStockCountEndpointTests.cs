using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using StockFlow.Application.Authorization;
using StockFlow.Application.Exceptions;
using StockFlow.Application.StockCounts.CreateStockCount;
using StockFlow.Domain.Enums;

namespace StockFlow.API.Tests;

public sealed class CreateStockCountEndpointTests
{
    private const string Endpoint = "/api/stock-counts";

    [Theory]
    [InlineData(StockFlowRoles.Administrator)]
    [InlineData(StockFlowRoles.InventoryManager)]
    [InlineData(StockFlowRoles.WarehouseStaff)]
    public async Task Create_AuthorizedRoleGetsDraftAndLocation(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<CreateStockCountResult>();
        Assert.NotNull(result);
        var saved = Assert.Single(factory.StockCounts.SavedCounts);
        Assert.Equal(saved.Id, result.StockCountId);
        Assert.NotEqual(Guid.Empty, result.StockCountId);
        Assert.Equal(factory.Warehouse.Id, result.WarehouseId);
        Assert.Equal("Cycle count", result.Reference);
        Assert.Equal(StockCountStatus.Draft, result.Status);
        Assert.Equal(factory.User.Id, result.CreatedByUserId);
        Assert.Equal(factory.OccurredAt, result.CreatedAt);
        Assert.Equal(factory.Warehouse.Code, saved.WarehouseCode);
        Assert.Equal(factory.Warehouse.Name, saved.WarehouseName);
        Assert.Empty(saved.Lines);
        Assert.EndsWith($"{Endpoint}/{saved.Id}", response.Headers.Location?.ToString());
        Assert.Equal(1, factory.StockCounts.DraftSaveCallCount);
        Assert.Equal(0, factory.Inventories.GetCallCount);
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }

    [Theory]
    [InlineData("WarehouseId", "missing")]
    [InlineData("WarehouseId", "null")]
    [InlineData("WarehouseId", "emptyGuid")]
    [InlineData("WarehouseId", "malformed")]
    [InlineData("Reference", "missing")]
    [InlineData("Reference", "null")]
    [InlineData("Reference", "empty")]
    [InlineData("Reference", "blank")]
    [InlineData("Reference", "wrongType")]
    public async Task Create_InvalidRequestDoesNotSave(string field, string invalid)
    {
        using var factory = new StockFlowApiFactory();
        var request = Request(factory);
        if (invalid == "missing") request.Remove(field);
        else request[field] = invalid switch
        {
            "null" => null,
            "emptyGuid" => Guid.Empty,
            "malformed" => "not-a-guid",
            "empty" => "",
            "wrongType" => 123,
            _ => " \t\r\n"
        };
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, request);

        var problem = await AssertProblem(response, HttpStatusCode.BadRequest);
        Assert.True(problem.GetProperty("errors").EnumerateObject().Any());
        AssertNoSave(factory);
    }

    [Theory]
    [InlineData(StockFlowRoles.Viewer)]
    [InlineData(StockFlowRoles.PurchasingOfficer)]
    [InlineData(StockFlowRoles.PurchasingManager)]
    [InlineData("UnknownRole")]
    public async Task Create_WithoutManageCapabilityIsForbidden(string role)
    {
        using var factory = new StockFlowApiFactory();
        factory.User.Roles = [role];
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        await AssertProblem(response, HttpStatusCode.Forbidden);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Create_AnonymousRequestIsUnauthorized()
    {
        using var factory = new StockFlowApiFactory();
        factory.User.IsAuthenticated = false;
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        await AssertProblem(response, HttpStatusCode.Unauthorized);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Create_MissingAntiforgeryTokenDoesNotSave()
    {
        using var factory = new StockFlowApiFactory();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
        });

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Create_MissingWarehouseReturns404()
    {
        using var factory = new StockFlowApiFactory();
        factory.Warehouses.Warehouse = null;
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        await AssertProblem(response, HttpStatusCode.NotFound);
        AssertNoSave(factory);
    }

    [Fact]
    public async Task Create_InactiveWarehouseReturns409()
    {
        using var factory = new StockFlowApiFactory();
        factory.Warehouse.Deactivate();
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        await AssertProblem(response, HttpStatusCode.Conflict);
        AssertNoSave(factory);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_SaveFailureDoesNotReturnCreated(bool conflict)
    {
        using var factory = new StockFlowApiFactory();
        const string privateDetail = "Private persistence details";
        factory.StockCounts.SaveException = conflict
            ? new StockCountConflictException(Guid.NewGuid(), "The stock count changed.")
            : new InvalidOperationException(privateDetail);
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, Request(factory));

        var problem = await AssertProblem(response, conflict ? HttpStatusCode.Conflict : HttpStatusCode.InternalServerError);
        Assert.DoesNotContain(privateDetail, problem.GetRawText());
        Assert.Null(response.Headers.Location);
        Assert.Empty(factory.StockCounts.SavedCounts);
        Assert.Equal(1, factory.StockCounts.DraftSaveCallCount);
    }

    [Fact]
    public async Task Create_ClientCannotSupplyLifecycleOrAttributionFields()
    {
        using var factory = new StockFlowApiFactory();
        var request = Request(factory);
        request["CreatedByUserId"] = Guid.NewGuid();
        request["CreatedAt"] = factory.OccurredAt.AddYears(-1);
        request["Status"] = StockCountStatus.Applied;
        request["WarehouseName"] = "Forged warehouse";
        using var client = await factory.CreateClientWithAntiforgeryAsync();

        using var response = await client.PostAsJsonAsync(Endpoint, request);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = Assert.Single(factory.StockCounts.SavedCounts);
        Assert.Equal(factory.User.Id, saved.CreatedByUserId);
        Assert.Equal(factory.OccurredAt, saved.CreatedAt);
        Assert.Equal(StockCountStatus.Draft, saved.Status);
        Assert.Equal(factory.Warehouse.Name, saved.WarehouseName);
    }

    private static Dictionary<string, object?> Request(StockFlowApiFactory factory) => new()
    {
        ["WarehouseId"] = factory.Warehouse.Id, ["Reference"] = "  Cycle count  "
    };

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
