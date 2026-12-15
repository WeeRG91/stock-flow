using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.API.Errors;
using StockFlow.Application.Exceptions;

namespace StockFlow.API.Tests;

public sealed class StockCountConflictExceptionTests
{
    [Fact]
    public async Task Handler_MapsStockCountConflictTo409ProblemDetails()
    {
        var services = new ServiceCollection();
        services.AddOptions();
        using var provider = services.BuildServiceProvider();
        using var body = new MemoryStream();
        var id = Guid.NewGuid();
        var path = $"/api/stock-counts/{id}/apply";
        var context = new DefaultHttpContext
        {
            RequestServices = provider,
            TraceIdentifier = "stock-count-conflict-test"
        };
        context.Request.Path = path;
        context.Response.Body = body;
        const string message = "Inventory changed after counting. Obtain a fresh snapshot and recount.";

        var handled = await new ApiExceptionHandler(NullLogger<ApiExceptionHandler>.Instance)
            .TryHandleAsync(context, new StockCountConflictException(id, message), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        body.Position = 0;
        using var json = await JsonDocument.ParseAsync(body);
        var problem = json.RootElement;
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal("Stock count conflict", problem.GetProperty("title").GetString());
        Assert.Equal(message, problem.GetProperty("detail").GetString());
        Assert.Equal(path, problem.GetProperty("instance").GetString());
        Assert.Equal(context.TraceIdentifier, problem.GetProperty("traceId").GetString());
    }

    [Fact]
    public async Task ApiPipeline_PreservesStockCountConflictAs409()
    {
        using var factory = new StockFlowApiFactory();
        var id = Guid.NewGuid();
        const string message = "The stock count changed. Reload before continuing.";
        factory.StockCountReader.ReadException = new StockCountConflictException(id, message);
        using var client = factory.CreateClient();
        var path = $"/api/stock-counts/{id}";

        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(409, problem.GetProperty("status").GetInt32());
        Assert.Equal("Stock count conflict", problem.GetProperty("title").GetString());
        Assert.Equal(message, problem.GetProperty("detail").GetString());
        Assert.Equal(path, problem.GetProperty("instance").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        Assert.Equal(0, factory.Inventories.SaveCallCount);
    }
}
