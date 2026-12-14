using StockFlow.Domain.Entities;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Application.Abstractions.Persistence
{
    public interface IStockCountRepository
    {
        /// <summary>
        /// Loads a tracked stock count with all its observation lines.
        /// Returns null when the count does not exist.
        /// </summary>
        Task<(StockCount Count, Guid Version)?> GetByIdAsync(
            Guid stockCountId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Commits a new Draft count or Draft changes to a count
        /// loaded in the current persistence scope.
        /// </summary>
        Task SaveDraftAsync(
            StockCount stockCount,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Commits the tracked count's Draft-to-Submitted transition.
        /// Does not adjust inventory or create stock movements.
        /// </summary>
        Task SaveSubmissionAsync(
            StockCount stockCount,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Commits the tracked count's Submitted-to-Approved
        /// or Submitted-to-Rejected transition and review history.
        /// Does not adjust inventory.
        /// </summary>
        Task SaveReviewAsync(
            StockCount stockCount,
            CancellationToken cancellationToken = default);

        Task SaveApplicationAsync(
            StockCount stockCount,
            IReadOnlyList<InventoryEntity> inventories,
            CancellationToken cancellationToken = default);
    }
}
