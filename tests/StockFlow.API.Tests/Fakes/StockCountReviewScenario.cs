using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.API.Tests.Fakes;

internal sealed class StockCountReviewScenario : IDisposable
{
    public StockFlowApiFactory Factory { get; } = new();
    public StockCount Count { get; }
    public InventoryEntity Inventory { get; }
    public Guid Version { get; } = Guid.NewGuid();
    public StockCountLine[] OriginalLines { get; }

    public StockCountReviewScenario(StockCountStatus status = StockCountStatus.Submitted,
        bool counterIsCurrentUser = false, bool submitterIsCurrentUser = false, int counted = 97)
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
            100, counted, "123", Factory.OccurredAt.AddMinutes(-3),
            counterIsCurrentUser ? Factory.User.Id : Guid.NewGuid(), "Shelf checked");
        if (status != StockCountStatus.Draft)
            Count.Submit(Factory.OccurredAt.AddMinutes(-2), submitterIsCurrentUser ? Factory.User.Id : Guid.NewGuid());
        if (status is StockCountStatus.Approved or StockCountStatus.Applied)
            Count.Approve(Factory.OccurredAt.AddMinutes(-1), Guid.NewGuid(), "Previous review");
        if (status == StockCountStatus.Rejected)
            Count.Reject(Factory.OccurredAt.AddMinutes(-1), Guid.NewGuid(), "Previous rejection");
        if (status == StockCountStatus.Applied)
            Count.MarkApplied(Factory.OccurredAt, Guid.NewGuid());
        Factory.StockCounts.Add(Count, Version);
        OriginalLines = Count.Lines.ToArray();
    }

    public string Url(string action) => $"/api/stock-counts/{Count.Id}/{action}";
    public Dictionary<string, object?> Request() => new()
    {
        ["ExpectedVersion"] = Version, ["Reason"] = "  Independent review  "
    };

    public void AssertInventoryUnchanged()
    {
        Assert.Equal(100, Inventory.QuantityOnHand);
        Assert.Equal(30, Inventory.QuantityReserved);
        Assert.Empty(Inventory.PendingMovements);
        Assert.Equal(OriginalLines, Count.Lines.ToArray());
        Assert.Equal(0, Factory.Inventories.SaveCallCount);
    }

    public void AssertNoReviewSaved()
    {
        Assert.Equal(0, Factory.StockCounts.ReviewSaveCallCount);
        Assert.Empty(Factory.StockCounts.SavedCounts);
        Assert.Equal(0, Factory.StockCounts.DraftSaveCallCount);
        Assert.Equal(0, Factory.StockCounts.SubmissionSaveCallCount);
        Assert.Equal(0, Factory.Inventories.SaveCallCount);
    }

    public void Dispose() => Factory.Dispose();
}
