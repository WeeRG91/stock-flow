using Microsoft.Extensions.DependencyInjection;
using StockFlow.Application.Abstractions.Persistence;
using Microsoft.AspNetCore.Identity;
using StockFlow.Infrastructure.Persistence;
using StockFlow.Infrastructure.Persistence.Repositories;
using StockFlow.Application.StockReservations;
using StockFlow.Infrastructure.StockReservations;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using StockFlow.Application.StockCounts;
using StockFlow.Infrastructure.StockCounts;
using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Infrastructure.Inventory.GetInventoryMovements;
using StockFlow.Application.Inventory.Reconciliation;
using StockFlow.Infrastructure.Inventory.Reconciliation;

namespace StockFlow.Infrastructure.Tests
{
    public class DependencyInjectionTests
    {
        [Fact]
        public void AddInfrastructure_RegistersRepositoriesWithScopedLifetimes()
        {
            // Arrange
            var services = new ServiceCollection();

            services.AddAuthentication().AddIdentityCookies();

            services.AddInfrastructure(
                "Host=localhost;Database=stockflow_di_test");

            using var provider = services.BuildServiceProvider(
                new ServiceProviderOptions
                {
                    ValidateScopes = true,
                    ValidateOnBuild = true
                });

            using var firstScope = provider.CreateScope();
            using var secondScope = provider.CreateScope();

            // Act
            var firstContext = firstScope.ServiceProvider
                .GetRequiredService<StockFlowDbContext>();

            var secondContext = secondScope.ServiceProvider
                .GetRequiredService<StockFlowDbContext>();

            var inventories = firstScope.ServiceProvider
                .GetRequiredService<IInventoryRepository>();

            var products = firstScope.ServiceProvider
                .GetRequiredService<IProductRepository>();

            var warehouses = firstScope.ServiceProvider
                .GetRequiredService<IWarehouseRepository>();

            var reservations = firstScope.ServiceProvider
                .GetRequiredService<IStockReservationRepository>();

            var stockCounts = firstScope.ServiceProvider
                .GetRequiredService<IStockCountRepository>();

            // Assert
            Assert.IsType<InventoryRepository>(inventories);
            Assert.IsType<ProductRepository>(products);
            Assert.IsType<WarehouseRepository>(warehouses);
            Assert.IsType<StockReservationRepository>(reservations);
            Assert.IsType<StockCountRepository>(stockCounts);
            Assert.Same(stockCounts,
                firstScope.ServiceProvider.GetRequiredService<IStockCountRepository>());
            Assert.NotSame(stockCounts,
                secondScope.ServiceProvider.GetRequiredService<IStockCountRepository>());
            var movementReader = firstScope.ServiceProvider.GetRequiredService<IInventoryMovementReadService>();
            Assert.IsType<InventoryMovementReadService>(movementReader);
            Assert.Same(movementReader,
                firstScope.ServiceProvider.GetRequiredService<IInventoryMovementReadService>());
            Assert.NotSame(movementReader,
                secondScope.ServiceProvider.GetRequiredService<IInventoryMovementReadService>());
            var reconciliationReader = firstScope.ServiceProvider.GetRequiredService<IInventoryReconciliationReadService>();
            Assert.IsType<InventoryReconciliationReadService>(reconciliationReader);
            Assert.Same(reconciliationReader,
                firstScope.ServiceProvider.GetRequiredService<IInventoryReconciliationReadService>());
            Assert.NotSame(reconciliationReader,
                secondScope.ServiceProvider.GetRequiredService<IInventoryReconciliationReadService>());
            var outstandingReader = firstScope.ServiceProvider.GetRequiredService<IOutstandingTransferReadService>();
            Assert.IsType<OutstandingTransferReadService>(outstandingReader);
            Assert.Same(outstandingReader,
                firstScope.ServiceProvider.GetRequiredService<IOutstandingTransferReadService>());
            Assert.NotSame(outstandingReader,
                secondScope.ServiceProvider.GetRequiredService<IOutstandingTransferReadService>());
            var countReader = firstScope.ServiceProvider.GetRequiredService<IStockCountReadService>();
            Assert.IsType<StockCountReadService>(countReader);
            Assert.Same(countReader,
                firstScope.ServiceProvider.GetRequiredService<IStockCountReadService>());
            Assert.NotSame(countReader,
                secondScope.ServiceProvider.GetRequiredService<IStockCountReadService>());
            var reservationReader = firstScope.ServiceProvider.GetRequiredService<IStockReservationReadService>();
            Assert.IsType<StockReservationReadService>(reservationReader);
            Assert.Same(reservationReader,
                firstScope.ServiceProvider.GetRequiredService<IStockReservationReadService>());
            Assert.NotSame(reservationReader,
                secondScope.ServiceProvider.GetRequiredService<IStockReservationReadService>());
            Assert.Same(
                reservations,
                firstScope.ServiceProvider.GetRequiredService<IStockReservationRepository>());
            Assert.NotSame(
                reservations,
                secondScope.ServiceProvider.GetRequiredService<IStockReservationRepository>());

            Assert.Same(
                firstContext,
                firstScope.ServiceProvider
                    .GetRequiredService<StockFlowDbContext>());

            Assert.NotSame(firstContext, secondContext);

            Assert.Same(
                inventories,
                firstScope.ServiceProvider
                    .GetRequiredService<IInventoryRepository>());

            Assert.NotSame(
                inventories,
                secondScope.ServiceProvider
                    .GetRequiredService<IInventoryRepository>());

            Assert.Same(
                products,
                firstScope.ServiceProvider
                    .GetRequiredService<IProductRepository>());

            Assert.NotSame(
                products,
                secondScope.ServiceProvider
                    .GetRequiredService<IProductRepository>());

            Assert.Same(
                warehouses,
                firstScope.ServiceProvider
                    .GetRequiredService<IWarehouseRepository>());

            Assert.NotSame(
                warehouses,
                secondScope.ServiceProvider
                    .GetRequiredService<IWarehouseRepository>());
        }

        [Fact]
        public async Task StockCountAndInventoryRepositories_UseTheScopesDbContext()
        {
            var services = new ServiceCollection();
            services.AddAuthentication().AddIdentityCookies();
            services.AddInfrastructure("Host=localhost;Database=unused_scoped_context_test");
            var connections = new CaptureAndRejectConnections();
            services.AddDbContext<StockFlowDbContext>(options =>
                options.AddInterceptors(connections));
            using var provider = services.BuildServiceProvider(new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });
            using var scope = provider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>();
            var counts = scope.ServiceProvider.GetRequiredService<IStockCountRepository>();
            var inventories = scope.ServiceProvider.GetRequiredService<IInventoryRepository>();
            var reader = scope.ServiceProvider.GetRequiredService<IStockCountReadService>();

            var countFailure = await Assert.ThrowsAsync<InvalidOperationException>(
                () => counts.GetByIdAsync(Guid.NewGuid()));
            var inventoryFailure = await Assert.ThrowsAsync<InvalidOperationException>(
                () => inventories.GetByIdAsync(Guid.NewGuid()));
            var readerFailure = await Assert.ThrowsAsync<InvalidOperationException>(
                () => reader.GetPageAsync(1, 20, null, null, null));

            Assert.Equal("Database connection deliberately blocked.", countFailure.Message);
            Assert.Equal("Database connection deliberately blocked.", inventoryFailure.Message);
            Assert.Equal("Database connection deliberately blocked.", readerFailure.Message);
            Assert.Equal(3, connections.Contexts.Count);
            Assert.All(connections.Contexts, actual => Assert.Same(context, actual));
        }

        private sealed class CaptureAndRejectConnections : DbConnectionInterceptor
        {
            public List<DbContext?> Contexts { get; } = [];

            public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
                DbConnection connection,
                ConnectionEventData eventData,
                InterceptionResult result,
                CancellationToken cancellationToken = default)
            {
                Contexts.Add(eventData.Context);
                throw new InvalidOperationException("Database connection deliberately blocked.");
            }
        }
    }
}
