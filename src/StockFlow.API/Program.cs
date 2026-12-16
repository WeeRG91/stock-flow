using Hangfire;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StockFlow.API.Antiforgery;
using StockFlow.API.Authorization;
using StockFlow.API.Errors;
using StockFlow.API.Hubs;
using StockFlow.API.Notifications;
using StockFlow.API.RateLimiting;
using StockFlow.Application.Abstractions;
using StockFlow.Application.Abstractions.Notifications;
using StockFlow.Application.Authorization;
using StockFlow.Application.GoodsReceipts.ConfirmGoodsReceipt;
using StockFlow.Application.GoodsReceipts.GetGoodsReceipts;
using StockFlow.Application.Inventory.GetInventory;
using StockFlow.Application.Inventory.GetInventoryMovements;
using StockFlow.Application.Inventory.MonitorLowStock;
using StockFlow.Application.Inventory.ReceiveStock;
using StockFlow.Application.Inventory.Reconciliation.GetInventoryReconciliation;
using StockFlow.Application.Inventory.Reconciliation.GetOutstandingTransfers;
using StockFlow.Application.Products.GetProductById;
using StockFlow.Application.Products.GetProducts;
using StockFlow.Application.PurchaseOrders.ApprovePurchaseOrder;
using StockFlow.Application.PurchaseOrders.CreatePurchaseOrder;
using StockFlow.Application.PurchaseOrders.GetPurchaseOrderById;
using StockFlow.Application.PurchaseOrders.GetPurchaseOrders;
using StockFlow.Application.PurchaseOrders.MonitorOverduePurchaseOrders;
using StockFlow.Application.PurchaseOrders.RejectPurchaseOrder;
using StockFlow.Application.PurchaseOrders.SubmitPurchaseOrder;
using StockFlow.Application.PurchaseOrders.UpdateDraftPurchaseOrder;
using StockFlow.Application.PurchasingNotifications.GetPurchasingNotifications;
using StockFlow.Application.PurchasingNotifications.MarkPurchasingNotificationAsRead;
using StockFlow.Application.StockCounts.AddStockCountLine;
using StockFlow.Application.StockCounts.ApplyStockCount;
using StockFlow.Application.StockCounts.ApproveStockCount;
using StockFlow.Application.StockCounts.CreateStockCount;
using StockFlow.Application.StockCounts.GetStockCountById;
using StockFlow.Application.StockCounts.GetStockCountInventorySnapshot;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Application.StockCounts.RejectStockCount;
using StockFlow.Application.StockCounts.RemoveStockCountLine;
using StockFlow.Application.StockCounts.SubmitStockCount;
using StockFlow.Application.StockReservations.CreateStockReservation;
using StockFlow.Application.StockReservations.FulfillStockReservation;
using StockFlow.Application.StockReservations.GetStockReservationById;
using StockFlow.Application.StockReservations.GetStockReservations;
using StockFlow.Application.StockReservations.ReleaseStockReservation;
using StockFlow.Application.Suppliers.ActivateSupplier;
using StockFlow.Application.Suppliers.CreateSupplier;
using StockFlow.Application.Suppliers.DeactivateSupplier;
using StockFlow.Application.Suppliers.GetSupplierById;
using StockFlow.Application.Suppliers.GetSuppliers;
using StockFlow.Application.Suppliers.UpdateSupplier;
using StockFlow.Application.Transfers.CancelDraftTransfer;
using StockFlow.Application.Transfers.CreateTransfer;
using StockFlow.Application.Transfers.DispatchTransfer;
using StockFlow.Application.Transfers.GetTransferById;
using StockFlow.Application.Transfers.GetTransferReceipts;
using StockFlow.Application.Transfers.GetTransfers;
using StockFlow.Application.Transfers.ReceiveTransfer;
using StockFlow.Application.Transfers.UpdateDraftTransfer;
using StockFlow.Application.Warehouses.GetWarehouseById;
using StockFlow.Application.Warehouses.GetWarehouses;
using StockFlow.Infrastructure;
using StockFlow.Infrastructure.BackgroundJobs;
using StockFlow.Infrastructure.Development;
using StockFlow.Infrastructure.Identity;
using StockFlow.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddSignalR();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddScoped<ReceiveStockCommandHandler>();
builder.Services.AddScoped<GetProductsQueryHandler>();
builder.Services.AddScoped<GetProductByIdQueryHandler>();
builder.Services.AddScoped<GetWarehousesQueryHandler>();
builder.Services.AddScoped<GetInventoryQueryHandler>();
builder.Services.AddScoped<GetInventoryMovementsQueryHandler>();
builder.Services.AddScoped<GetLowStockInventoriesQueryHandler>();
builder.Services.AddScoped<MonitorLowStockCommandHandler>();
builder.Services.AddScoped<CreateSupplierCommandHandler>();
builder.Services.AddScoped<GetSuppliersQueryHandler>();
builder.Services.AddScoped<GetSupplierByIdQueryHandler>();
builder.Services.AddScoped<UpdateSupplierCommandHandler>();
builder.Services.AddScoped<ActivateSupplierCommandHandler>();
builder.Services.AddScoped<DeactivateSupplierCommandHandler>();
builder.Services.AddScoped<CreatePurchaseOrderCommandHandler>();
builder.Services.AddScoped<GetPurchaseOrderByIdQueryHandler>();
builder.Services.AddScoped<GetPurchaseOrdersQueryHandler>();
builder.Services.AddScoped<UpdateDraftPurchaseOrderCommandHandler>();
builder.Services.AddScoped<SubmitPurchaseOrderCommandHandler>();
builder.Services.AddScoped<ApprovePurchaseOrderCommandHandler>();
builder.Services.AddScoped<RejectPurchaseOrderCommandHandler>();
builder.Services.AddScoped<ConfirmGoodsReceiptCommandHandler>();
builder.Services.AddScoped<GetGoodsReceiptQueryHandler>();
builder.Services.AddScoped<GetPurchasingNotificationsQueryHandler>();
builder.Services.AddScoped<MarkPurchasingNotificationAsReadCommandHandler>();
builder.Services.AddScoped<MonitorOverduePurchaseOrdersCommandHandler>();
builder.Services.AddScoped<CreateTransferCommandHandler>();
builder.Services.AddScoped<UpdateDraftTransferCommandHandler>();
builder.Services.AddScoped<CancelDraftTransferCommandHandler>();
builder.Services.AddScoped<DispatchTransferCommandHandler>();
builder.Services.AddScoped<ReceiveTransferCommandHandler>();
builder.Services.AddScoped<GetTransfersQueryHandler>();
builder.Services.AddScoped<GetTransferByIdQueryHandler>();
builder.Services.AddScoped<GetTransferReceiptsQueryHandler>();
builder.Services.AddScoped<GetWarehouseByIdQueryHandler>();
builder.Services.AddScoped<CreateStockReservationCommandHandler>();
builder.Services.AddScoped<ReleaseStockReservationCommandHandler>();
builder.Services.AddScoped<FulfillStockReservationCommandHandler>();
builder.Services.AddScoped<GetStockReservationByIdQueryHandler>();
builder.Services.AddScoped<GetStockReservationsQueryHandler>();
builder.Services.AddScoped<GetStockCountsQueryHandler>();
builder.Services.AddScoped<GetStockCountByIdQueryHandler>();
builder.Services.AddScoped<GetStockCountInventorySnapshotQueryHandler>();
builder.Services.AddScoped<CreateStockCountCommandHandler>();
builder.Services.AddScoped<AddStockCountLineCommandHandler>();
builder.Services.AddScoped<RemoveStockCountLineCommandHandler>();
builder.Services.AddScoped<SubmitStockCountCommandHandler>();
builder.Services.AddScoped<ApproveStockCountCommandHandler>();
builder.Services.AddScoped<RejectStockCountCommandHandler>();
builder.Services.AddScoped<ApplyStockCountCommandHandler>();
builder.Services.AddScoped<GetInventoryReconciliationQueryHandler>();
builder.Services.AddScoped<GetOutstandingTransfersQueryHandler>();

builder.Services.AddScoped<IInventoryChangeNotifier, SignalRInventoryChangeNotifier>();
builder.Services.AddScoped<IPurchasingChangeNotifier, SignalRPurchasingChangeNotifier>();
builder.Services.AddScoped<ITransferChangeNotifier, SignalRTransferChangeNotifier>();

var connectionString = builder.Configuration.GetConnectionString("StockFlow");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Configure ConnectionStrings:StockFlow before starting the API.");
}

builder.Services.AddInfrastructure(connectionString);
builder.Services.AddStockFlowAuthentication();
builder.Services.AddStockFlowAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HttpCurrentUser>();
builder.Services.AddStockFlowAntiforgery();
builder.Services.AddStockFlowRateLimiting();

var configureDemoMonitoring =
    builder.Configuration.GetValue<bool>("ConfigureDemoMonitoring");

var provisionDevelopmentIdentity = builder.Configuration.GetValue<bool>("ProvisionDevelopmentIdentity");

if (provisionDevelopmentIdentity &&
    !builder.Environment.IsDevelopment())
{
    throw new InvalidOperationException(
        "Development identity provisioning requires Development.");
}

var runBackgroundJobs =
    builder.Environment.IsDevelopment() &&
    builder.Configuration.GetValue<bool>("BackgroundJobs:Enabled", true) &&
    !builder.Configuration.GetValue<bool>("SeedDevelopmentData") &&
    !configureDemoMonitoring &&
    !provisionDevelopmentIdentity;

if (runBackgroundJobs)
{
    builder.Services.AddStockFlowBackgroundJobs(connectionString);

    builder.Services.AddHangfireServer(options =>
    {
        options.WorkerCount = 2;
    });
}

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("MobileDevelopment", policy =>
        {
            policy
                .WithOrigins("https://localhost")
                .WithMethods("GET", "POST")
                .WithHeaders(
                    "Accept",
                    "Content-Type",
                    "X-CSRF-TOKEN")
                .AllowCredentials();
        });
    });
}

var app = builder.Build();

if (provisionDevelopmentIdentity)
{
    var password = builder.Configuration["DevelopmentIdentity:Password"];

    if (string.IsNullOrWhiteSpace(password))
    {
        throw new InvalidOperationException(
            "Configure DevelopmentIdentity:Password before provisioning.");
    }

    await using (var scope = app.Services.CreateAsyncScope())
    {
        var roles = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

        var users = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        await DevelopmentIdentitySeeder.SeedRolesAsync(roles);
        await DevelopmentIdentitySeeder.SeedUsersAsync(users, password);
    }

    app.Logger.LogInformation(
        "Development identity provisioning completed.");

    await app.DisposeAsync();
    return;
}

if (builder.Configuration.GetValue<bool>("SeedDevelopmentData"))
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Development data can only be seeded in Development.");
    }

    await using (var scope = app.Services.CreateAsyncScope())
    {
        var context = scope.ServiceProvider
            .GetRequiredService<StockFlowDbContext>();

        await DevelopmentDataSeeder.SeedAsync(context);
    }

    app.Logger.LogInformation(
        "Synthetic development catalog setup completed.");

    await app.DisposeAsync();
    return;
}

if (configureDemoMonitoring)
{
    if (!app.Environment.IsDevelopment())
    {
        throw new InvalidOperationException(
            "Demo monitoring setup requires Development.");
    }

    await using (var scope = app.Services.CreateAsyncScope())
    {
        var context = scope.ServiceProvider.GetRequiredService<StockFlowDbContext>();

        var inventory = await DevelopmentMonitoringSetup.ConfigureAsync(context);

        app.Logger.LogInformation(
            "Demo monitoring configured. Inventory: {InventoryId}; " +
            "Product: {ProductId}; Warehouse: {WarehouseId}; " +
            "Quantity: {Quantity}; Threshold: {Threshold}.",
            inventory.Id,
            inventory.ProductId,
            inventory.WarehouseId,
            inventory.QuantityOnHand,
            inventory.ReorderThreshold);
    }

    await app.DisposeAsync();
    return;
}

app.UseExceptionHandler();
app.UseRouting();

if (app.Environment.IsDevelopment())
{
    app.UseCors("MobileDevelopment");
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

if (runBackgroundJobs)
{
    app.MapHangfireDashboard("/hangfire")
        .RequireAuthorization(StockFlowPolicies.BackgroundJobsManage);

    var recurringJobs = app.Services
        .GetRequiredService<IRecurringJobManager>();

    BackgroundJobScheduling.RegisterRecurringJobs(recurringJobs);
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapControllers();

app.MapHub<InventoryHub>(
    "/hubs/inventory",
    options =>
    {
        options.CloseOnAuthenticationExpiration = true;
    })
    .RequireAuthorization(StockFlowPolicies.InventoryRead);

app.MapHub<PurchasingHub>(
    "/hubs/purchasing",
    options =>
    {
        options.CloseOnAuthenticationExpiration = true;
    })
    .RequireAuthorization(StockFlowPolicies.PurchaseOrdersRead);

app.MapHub<TransferHub>(
    "/hubs/transfers",
    options =>
    {
        options.CloseOnAuthenticationExpiration = true;
    })
    .RequireAuthorization(StockFlowPolicies.TransfersRead);

if (builder.Configuration.GetValue<bool>("RunDemoJob"))
{
    if (!runBackgroundJobs)
    {
        throw new InvalidOperationException(
            "The demonstration job requires development background processing.");
    }

    var jobClient = app.Services
        .GetRequiredService<IBackgroundJobClient>();

    var jobId = jobClient.Enqueue<DevelopmentDemoJob>(
        job => job.ExecuteAsync(CancellationToken.None));

    app.Logger.LogInformation(
        "Development demonstration job enqueued with ID {JobId}.",
        jobId);
}

app.Run();

public partial class Program
{
}
