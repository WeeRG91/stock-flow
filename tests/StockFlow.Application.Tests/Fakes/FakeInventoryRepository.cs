using StockFlow.Application.Abstractions.Persistence;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Tests.Fakes
{
    public sealed class FakeInventoryRepository : IInventoryRepository
    {
        private readonly Dictionary<(Guid, Guid), InventoryEntity>
            _inventories = new();
        private readonly Dictionary<Guid, string> _versions = new();

        public int GetCallCount { get; private set; }
        public int SaveCallCount { get; private set; }
        public InventoryEntity? LastSavedInventory { get; private set; }
        public Exception? SaveException { get; set; }

        public Task<InventoryEntity?> GetByIdAsync(
            Guid inventoryId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GetCallCount++;

            return Task.FromResult(
                _inventories.Values.SingleOrDefault(
                    inventory => inventory.Id == inventoryId));
        }

        public async Task<(InventoryEntity Inventory, string Version)?> GetByIdWithVersionAsync(
            Guid inventoryId,
            CancellationToken cancellationToken = default)
        {
            var inventory = await GetByIdAsync(inventoryId, cancellationToken);
            if (inventory is null) return null;
            return (inventory, _versions.GetValueOrDefault(inventory.Id, "1"));
        }

        public void Add(InventoryEntity inventory, string version = "1")
        {
            _inventories.Add(
                (inventory.ProductId, inventory.WarehouseId),
                inventory);
            _versions[inventory.Id] = version;
        }

        public Task<InventoryEntity?> GetByProductAndWarehouseAsync(
            Guid productId,
            Guid warehouseId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            GetCallCount++;

            _inventories.TryGetValue(
                (productId, warehouseId),
                out var inventory);

            return Task.FromResult<InventoryEntity?>(inventory);
        }

        public Task SaveAsync(
            InventoryEntity inventory,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveCallCount++;

            if (SaveException is not null)
            {
                return Task.FromException(SaveException);
            }

            _inventories[(inventory.ProductId, inventory.WarehouseId)] =
                inventory;

            LastSavedInventory = inventory;

            return Task.CompletedTask;
        }
    }
}
