using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Application.StockCounts.AddStockCountLine;
using StockFlow.Application.StockCounts.ApplyStockCount;
using StockFlow.Application.StockCounts.ApproveStockCount;
using StockFlow.Application.StockCounts.CreateStockCount;
using StockFlow.Application.StockCounts.GetStockCountById;
using StockFlow.Application.StockCounts.GetStockCountInventorySnapshot;
using StockFlow.Application.StockCounts.RejectStockCount;
using StockFlow.Application.StockCounts.RemoveStockCountLine;
using StockFlow.Application.StockCounts.SubmitStockCount;

namespace StockFlow.API.Tests;

public sealed class StockCountServiceRegistrationTests
{
    [Theory]
    [InlineData(typeof(GetStockCountsQueryHandler))]
    [InlineData(typeof(GetStockCountByIdQueryHandler))]
    [InlineData(typeof(GetStockCountInventorySnapshotQueryHandler))]
    [InlineData(typeof(CreateStockCountCommandHandler))]
    [InlineData(typeof(AddStockCountLineCommandHandler))]
    [InlineData(typeof(RemoveStockCountLineCommandHandler))]
    [InlineData(typeof(SubmitStockCountCommandHandler))]
    [InlineData(typeof(ApproveStockCountCommandHandler))]
    [InlineData(typeof(RejectStockCountCommandHandler))]
    [InlineData(typeof(ApplyStockCountCommandHandler))]
    public void Handler_ResolvesFromApiHostWithScopedLifetime(Type handlerType)
    {
        using var factory = new StockFlowApiFactory();
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();

        var handler = first.ServiceProvider.GetRequiredService(handlerType);

        Assert.Same(handler, first.ServiceProvider.GetRequiredService(handlerType));
        Assert.NotSame(handler, second.ServiceProvider.GetRequiredService(handlerType));
        Assert.Same(factory.StockCountReader, first.ServiceProvider.GetRequiredService<IStockCountReadService>());
        // Resolving services does not execute a database query or bypass authorization.
    }
}
