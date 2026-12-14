using Microsoft.EntityFrameworkCore;
using Npgsql;
using StockFlow.Application.Abstractions.Persistence;
using StockFlow.Application.Exceptions;
using StockFlow.Domain.Entities;
using StockFlow.Domain.Enums;
using System.Globalization;
using InventoryEntity = StockFlow.Domain.Entities.Inventory;

namespace StockFlow.Infrastructure.Persistence.Repositories
{
    public sealed class StockCountRepository : IStockCountRepository
    {
        private readonly StockFlowDbContext _context;
        private readonly Dictionary<Guid, StockCountLine[]> _loadedLines = new();
        private bool _saveFailed = false;

        public StockCountRepository(StockFlowDbContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
        }

        public async Task<(StockCount Count, Guid Version)?> GetByIdAsync(
            Guid stockCountId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_saveFailed)
            {
                throw new InvalidOperationException(
                    "A previous save failed. Discard this scope and its DbContext.");
            }

            var stockCount = await _context.StockCounts
                .AsTracking()
                .AsSingleQuery()
                .Include(count => count.Lines)
                .SingleOrDefaultAsync(
                    count => count.Id == stockCountId,
                    cancellationToken);

            if (stockCount is null)
            {
                return null;
            }

            var version = _context.Entry(stockCount)
                .Property<Guid>("Version")
                .OriginalValue;

            _loadedLines.TryAdd(
                stockCount.Id,
                stockCount.Lines.ToArray());

            return (stockCount, version);
        }

        public async Task SaveDraftAsync(
            StockCount stockCount,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stockCount);
            EnsureSaveAllowed(cancellationToken);

            if (stockCount.Status != StockCountStatus.Draft)
            {
                throw new InvalidOperationException(
                    "Only Draft stock counts can be saved through this method.");
            }

            try
            {
                var tracker = _context.ChangeTracker;
                var previousAutoDetect = tracker.AutoDetectChangesEnabled;

                try
                {
                    tracker.AutoDetectChangesEnabled = false;

                    var entry = _context.Entry(stockCount);

                    if (entry.State == EntityState.Detached)
                    {
                        if (_loadedLines.ContainsKey(stockCount.Id))
                        {
                            throw new InvalidOperationException(
                                "A loaded stock count must remain tracked.");
                        }

                        entry = _context.StockCounts.Add(stockCount);
                    }
                    else if (entry.State is EntityState.Unchanged or EntityState.Modified)
                    {
                        if (entry.Property(count => count.Status).OriginalValue
                            != StockCountStatus.Draft)
                        {
                            throw new InvalidOperationException(
                                "The loaded stock count must also be a Draft.");
                        }

                        StageDraftLineChanges(stockCount);
                    }
                    else
                    {
                        throw new InvalidOperationException(
                            "Cannot save the stock count in its current tracking state.");
                    }

                    entry.Property<Guid>("Version").CurrentValue = Guid.NewGuid();
                }
                finally
                {
                    tracker.AutoDetectChangesEnabled = previousAutoDetect;
                }

                tracker.DetectChanges();

                await _context.SaveChangesAsync(cancellationToken);

                _loadedLines[stockCount.Id] = stockCount.Lines.ToArray();
            }
            catch (DbUpdateConcurrencyException)
            {
                _saveFailed = true;

                throw new StockCountConflictException(
                    stockCount.Id,
                    "The stock count changed during this operation. Reload it before continuing.");
            }
            catch
            {
                _saveFailed = true;
                throw;
            }
        }

        public async Task SaveSubmissionAsync(
            StockCount stockCount,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stockCount);
            EnsureSaveAllowed(cancellationToken);

            if (stockCount.Status != StockCountStatus.Submitted)
            {
                throw new InvalidOperationException(
                    "The stock count must be Submitted before saving its submission.");
            }

            try
            {
                var tracker = _context.ChangeTracker;
                var previousAutoDetect = tracker.AutoDetectChangesEnabled;

                try
                {
                    tracker.AutoDetectChangesEnabled = false;

                    var entry = _context.Entry(stockCount);

                    if (entry.State is not (
                        EntityState.Unchanged or EntityState.Modified))
                    {
                        throw new InvalidOperationException(
                            "Load the stock count before saving its submission.");
                    }

                    if (entry.Property(count => count.Status).OriginalValue
                        != StockCountStatus.Draft)
                    {
                        throw new InvalidOperationException(
                            "Submission requires an originally Draft stock count.");
                    }

                    if (!_loadedLines.TryGetValue(stockCount.Id, out var originalLines))
                    {
                        throw new InvalidOperationException(
                            "Load the stock count in this repository before submitting it.");
                    }

                    if (originalLines.Length != stockCount.Lines.Count ||
                        originalLines.Any(original =>
                            !stockCount.Lines.Any(current =>
                                ReferenceEquals(original, current))))
                    {
                        throw new InvalidOperationException(
                            "Save Draft observation changes before submitting the stock count.");
                    }

                    entry.Property<Guid>("Version").CurrentValue = Guid.NewGuid();
                }
                finally
                {
                    tracker.AutoDetectChangesEnabled = previousAutoDetect;
                }

                tracker.DetectChanges();

                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                _saveFailed = true;

                throw new StockCountConflictException(
                    stockCount.Id,
                    "The stock count changed during submission. Reload it before continuing.");
            }
            catch
            {
                _saveFailed = true;
                throw;
            }
        }

        public async Task SaveReviewAsync(
            StockCount stockCount,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stockCount);
            EnsureSaveAllowed(cancellationToken);

            if (stockCount.Status is not (
                StockCountStatus.Approved or StockCountStatus.Rejected))
            {
                throw new InvalidOperationException(
                    "The stock count must be Approved or Rejected before saving its review.");
            }

            try
            {
                var tracker = _context.ChangeTracker;
                var previousAutoDetect = tracker.AutoDetectChangesEnabled;

                try
                {
                    tracker.AutoDetectChangesEnabled = false;

                    var entry = _context.Entry(stockCount);

                    if (entry.State is not (
                        EntityState.Unchanged or EntityState.Modified))
                    {
                        throw new InvalidOperationException(
                            "Load the stock count before saving its review.");
                    }

                    if (entry.Property(count => count.Status).OriginalValue
                        != StockCountStatus.Submitted)
                    {
                        throw new InvalidOperationException(
                            "Review requires an originally Submitted stock count.");
                    }

                    if (!_loadedLines.TryGetValue(stockCount.Id, out var originalLines))
                    {
                        throw new InvalidOperationException(
                            "Load the stock count in this repository before reviewing it.");
                    }

                    if (originalLines.Length != stockCount.Lines.Count ||
                        originalLines.Any(original =>
                            !stockCount.Lines.Any(current =>
                                ReferenceEquals(original, current))))
                    {
                        throw new InvalidOperationException(
                            "Observation lines cannot change during review.");
                    }

                    entry.Property<Guid>("Version").CurrentValue = Guid.NewGuid();
                }
                finally
                {
                    tracker.AutoDetectChangesEnabled = previousAutoDetect;
                }

                tracker.DetectChanges();

                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                _saveFailed = true;

                throw new StockCountConflictException(
                    stockCount.Id,
                    "The stock count changed during review. Reload it before continuing.");
            }
            catch
            {
                _saveFailed = true;
                throw;
            }
        }

        public async Task SaveApplicationAsync(
    StockCount stockCount,
    IReadOnlyList<InventoryEntity> inventories,
    CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(stockCount);
            ArgumentNullException.ThrowIfNull(inventories);
            EnsureSaveAllowed(cancellationToken);

            var balances = inventories.ToArray();

            foreach (var inventory in balances)
            {
                ArgumentNullException.ThrowIfNull(inventory);
            }

            StockMovement[] movements;

            try
            {
                var tracker = _context.ChangeTracker;
                var previousAutoDetect = tracker.AutoDetectChangesEnabled;

                try
                {
                    tracker.AutoDetectChangesEnabled = false;

                    movements = StageApplicationChanges(stockCount, balances);
                }
                finally
                {
                    tracker.AutoDetectChangesEnabled = previousAutoDetect;
                }

                tracker.DetectChanges();

                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                _saveFailed = true;

                throw new StockCountConflictException(
                    stockCount.Id,
                    "The count or an inventory balance changed during application. Reload before continuing.");
            }
            catch (DbUpdateException exception)
                when (exception.InnerException is PostgresException
                {
                    SqlState: PostgresErrorCodes.UniqueViolation,
                    ConstraintName: "IX_StockMovements_StockCountLineId"
                })
            {
                _saveFailed = true;

                throw new StockCountConflictException(
                    stockCount.Id,
                    "An adjustment already exists for a stock count observation. Reload before continuing.");
            }
            catch
            {
                _saveFailed = true;
                throw;
            }

            foreach (var inventory in balances)
            {
                var persistedMovementIds = movements
                    .Where(movement => movement.InventoryId == inventory.Id)
                    .Select(movement => movement.Id)
                    .ToArray();

                inventory.AcknowledgePersistedMovements(persistedMovementIds);
            }
        }

        private void EnsureSaveAllowed(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (_saveFailed)
            {
                throw new InvalidOperationException(
                    "A previous save failed. Discard this scope and its DbContext.");
            }

            if (_context.Database.CurrentTransaction is not null ||
                System.Transactions.Transaction.Current is not null)
            {
                throw new InvalidOperationException(
                    "This save operation must own its commit boundary.");
            }
        }

        private void StageDraftLineChanges(StockCount stockCount)
        {
            if (!_loadedLines.TryGetValue(stockCount.Id, out var originalLines))
            {
                throw new InvalidOperationException(
                    "Load the stock count in this repository before updating it.");
            }

            var currentLines = stockCount.Lines.ToDictionary(line => line.Id);
            var originalIds = originalLines
                .Select(line => line.Id)
                .ToHashSet();

            foreach (var originalLine in originalLines)
            {
                if (currentLines.TryGetValue(originalLine.Id, out var currentLine) &&
                    !ReferenceEquals(originalLine, currentLine))
                {
                    throw new InvalidOperationException(
                        "Existing stock count observations cannot be replaced.");
                }
            }

            foreach (var originalLine in originalLines)
            {
                if (!currentLines.ContainsKey(originalLine.Id))
                {
                    _context.Entry(originalLine).State = EntityState.Deleted;
                }
            }

            foreach (var line in stockCount.Lines)
            {
                if (!originalIds.Contains(line.Id))
                {
                    var entry = _context.Entry(line);

                    if (entry.State != EntityState.Detached)
                    {
                        throw new InvalidOperationException(
                            "A new observation must not already be tracked.");
                    }

                    entry.Property<Guid>("StockCountId").CurrentValue = stockCount.Id;
                    entry.State = EntityState.Added;
                }
            }
        }

        private void ValidateInventoryForApplication(
            StockCount stockCount,
            StockCountLine line,
            InventoryEntity inventory)
        {
            var entry = _context.Entry(inventory);

            if (entry.State is not (
                EntityState.Unchanged or EntityState.Modified))
            {
                throw new InvalidOperationException(
                    "Each inventory must be loaded and tracked before applying a count.");
            }

            var originalVersion = entry.Property<uint>("Version")
                .OriginalValue
                .ToString(CultureInfo.InvariantCulture);

            if (inventory.Id != line.InventoryId ||
                inventory.ProductId != line.ProductId ||
                inventory.WarehouseId != stockCount.WarehouseId ||
                !string.Equals(
                    originalVersion,
                    line.CapturedInventoryVersion,
                    StringComparison.Ordinal) ||
                entry.Property(item => item.QuantityOnHand).OriginalValue
                    != line.CapturedQuantityOnHand)
            {
                throw new StockCountConflictException(
                    stockCount.Id,
                    "An inventory balance no longer matches the captured observation.");
            }

            if (inventory.QuantityOnHand != line.CountedQuantity ||
                inventory.QuantityReserved !=
                    entry.Property(item => item.QuantityReserved).OriginalValue)
            {
                throw new InvalidOperationException(
                    "Applying a count must set the observed quantity without changing reservations.");
            }

            if (line.Variance == 0)
            {
                if (inventory.PendingMovements.Count != 0)
                {
                    throw new InvalidOperationException(
                        "An unchanged balance must not have a pending movement.");
                }

                return;
            }

            if (inventory.PendingMovements.Count != 1)
            {
                throw new InvalidOperationException(
                    "Each adjusted balance must have exactly one pending movement.");
            }

            var movement = inventory.PendingMovements[0];

            if (movement.InventoryId != inventory.Id ||
                movement.Type != StockMovementType.Adjustment ||
                movement.QuantityChange != line.Variance ||
                movement.StockCountId != stockCount.Id ||
                movement.StockCountLineId != line.Id ||
                movement.OccurredAt != stockCount.AppliedAt)
            {
                throw new InvalidOperationException(
                    "The pending adjustment must match this stock count observation.");
            }
        }

        private StockMovement[] StageApplicationChanges(
            StockCount stockCount,
            IReadOnlyList<InventoryEntity> inventories)
        {
            var countEntry = _context.Entry(stockCount);

            if (countEntry.State is not (
                EntityState.Unchanged or EntityState.Modified) ||
                countEntry.Property(count => count.Status).OriginalValue 
                    != StockCountStatus.Approved ||
                stockCount.Status != StockCountStatus.Applied)
            {
                throw new InvalidOperationException(
                    "Application requires a tracked Approved-to-Applied transition.");
            }

            if (!_loadedLines.TryGetValue(stockCount.Id, out var originalLines) ||
                originalLines.Length != stockCount.Lines.Count ||
                originalLines.Any(original => 
                    !stockCount.Lines.Any(current => 
                        ReferenceEquals(original, current))))
            {
                throw new InvalidOperationException(
                    "Application must preserve the loaded observation lines.");
            }

            if (stockCount.Lines.Count == 0 ||
                inventories.Count != stockCount.Lines.Count ||
                inventories.Select(inventory => inventory.Id).Distinct().Count() 
                    != stockCount.Lines.Count)
            {
                throw new InvalidOperationException(
                    "Supply exactly one inventory balance for every observation.");
            }

            var inventoriesById = inventories.ToDictionary(
                inventory => inventory.Id);

            foreach (var line in stockCount.Lines)
            {
                if (!inventoriesById.TryGetValue(line.InventoryId, out var inventory))
                {
                    throw new InvalidOperationException(
                        "An observation's inventory balance is missing.");
                }

                ValidateInventoryForApplication(stockCount, line, inventory);
            }

            var movements = inventories
                .SelectMany(inventory => inventory.PendingMovements)
                .ToArray();

            foreach (var movement in movements)
            {
                if (_context.Entry(movement).State != EntityState.Detached)
                {
                    throw new InvalidOperationException(
                        "A pending adjustment is already tracked. Discard this scope.");
                }
            }

            countEntry.Property<Guid>("Version").CurrentValue = Guid.NewGuid();

            foreach (var inventory in inventories)
            {
                _context.Entry(inventory)
                    .Property(item => item.QuantityOnHand)
                    .IsModified = true;
            }

            _context.StockMovements.AddRange(movements);

            return movements;
        }
    }
}
