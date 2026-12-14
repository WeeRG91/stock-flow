using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Abstractions.Persistence
{
    public interface IInventoryRepository
    {
        Task<InventoryEntity?> GetByIdAsync(
            Guid inventoryId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Loads a tracked inventory and its original concurrency token.
        /// Returns null when the inventory does not exist.
        /// The version is opaque to Application.
        /// </summary>
        Task<(InventoryEntity Inventory, string Version)?> GetByIdWithVersionAsync(
            Guid inventoryId,
            CancellationToken cancellationToken = default);

        Task<InventoryEntity?> GetByProductAndWarehouseAsync(
            Guid productId,
            Guid warehouseId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Inserts or updates the inventory balance and persists its
        /// pending movements atomically, without duplicating movements
        /// already saved.
        /// </summary>
        Task SaveAsync(
            InventoryEntity inventory,
            CancellationToken cancellationToken = default);
    }
}
