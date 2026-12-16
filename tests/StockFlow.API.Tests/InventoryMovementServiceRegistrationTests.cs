using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Inventory.GetInventoryMovements;

namespace StockFlow.API.Tests;

public sealed class InventoryMovementServiceRegistrationTests
{
    [Fact]
    public void Handler_ResolvesWithScopedLifetimeAndUsesFakeReader()
    {
        using var factory = new StockFlowApiFactory();
        using var first = factory.Services.CreateScope();
        using var second = factory.Services.CreateScope();

        var handler = first.ServiceProvider.GetRequiredService<GetInventoryMovementsQueryHandler>();
        var reader = first.ServiceProvider.GetRequiredService<IInventoryMovementReadService>();

        Assert.Same(factory.MovementReader, reader);
        Assert.Same(handler, first.ServiceProvider.GetRequiredService<GetInventoryMovementsQueryHandler>());
        Assert.NotSame(handler, second.ServiceProvider.GetRequiredService<GetInventoryMovementsQueryHandler>());
        Assert.Same(reader, first.ServiceProvider.GetRequiredService<IInventoryMovementReadService>());
        Assert.Same(factory.MovementReader, second.ServiceProvider.GetRequiredService<IInventoryMovementReadService>());
        // Only service resolution: no database query and no authorization bypass.
    }
}
