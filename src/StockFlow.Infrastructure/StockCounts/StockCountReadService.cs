using Microsoft.EntityFrameworkCore;
using StockFlow.Application.StockCounts;
using StockFlow.Application.StockCounts.GetStockCounts;
using StockFlow.Domain.Enums;
using StockFlow.Infrastructure.Persistence;
using System.Net.NetworkInformation;

namespace StockFlow.Infrastructure.StockCounts
{
    public sealed class StockCountReadService : IStockCountReadService
    {
        private readonly StockFlowDbContext _context;

        public StockCountReadService(StockFlowDbContext context)
        {
            ArgumentNullException.ThrowIfNull(context);
            _context = context;
        }

        public async Task<GetStockCountsResult> GetPageAsync(int pageNumber, int pageSize, StockCountStatus? status, string? search, Guid? warehouseId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var counts = _context.StockCounts.AsNoTracking();

            if (status is { } selectedStatus)
            {
                counts = counts.Where(
                    count => count.Status == selectedStatus);
            }

            if (warehouseId is { } selectedWarehouseId)
            {
                counts = counts.Where(
                    count => count.WarehouseId == selectedWarehouseId);
            }

            if (search is not null)
            {
                var escapedSearch = search
                    .Replace("\\", "\\\\")
                    .Replace("%", "\\%")
                    .Replace("_", "\\_");

                var pattern = $"%{escapedSearch}%";

                counts = counts.Where(count =>
                    EF.Functions.ILike(count.Reference, pattern, "\\") ||
                    EF.Functions.ILike(count.WarehouseCode, pattern, "\\") ||
                    EF.Functions.ILike(count.WarehouseName, pattern, "\\"));
            }

            var offset = checked(
                (int)(((long)pageNumber - 1) * pageSize));

            var totalCount = await counts.CountAsync(cancellationToken);

            var items = await counts
                .OrderByDescending(count => count.CreatedAt)
                .ThenByDescending(count => count.Id)
                .Skip(offset)
                .Take(pageSize)
                .Select(count => new StockCountSummaryDto(
                    count.Id,
                    count.WarehouseId,
                    count.WarehouseCode,
                    count.WarehouseName,
                    count.Reference,
                    count.Status,
                    count.CreatedAt,
                    count.Lines.Count))
                .ToListAsync(cancellationToken);

            return new GetStockCountsResult(
                items,
                pageNumber,
                pageSize,
                totalCount);
        }

        public Task<StockCountDetailsDto?> GetByIdAsync(
            Guid stockCountId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return _context.StockCounts
                .AsNoTracking()
                .AsSingleQuery()
                .Where(count => count.Id == stockCountId)
                .Select(count => new StockCountDetailsDto(
                    count.Id,
                    count.WarehouseId,
                    count.WarehouseCode,
                    count.WarehouseName,
                    count.Reference,
                    count.Status,
                    count.CreatedAt,
                    count.CreatedByUserId,
                    count.SubmittedAt,
                    count.SubmittedByUserId,
                    count.ReviewedAt,
                    count.ReviewedByUserId,
                    count.ReviewReason,
                    count.AppliedAt,
                    count.AppliedByUserId,
                    EF.Property<Guid>(count, "Version"),
                    count.Lines
                        .OrderBy(line => line.ProductSku)
                        .ThenBy(line => line.Id)
                        .Select(line => new StockCountLineDto(
                            line.Id,
                            line.InventoryId,
                            line.ProductId,
                            line.ProductSku,
                            line.ProductName,
                            line.CapturedQuantityOnHand,
                            line.CountedQuantity,
                            line.CapturedInventoryVersion,
                            line.CountedAt,
                            line.CountedByUserId,
                            line.Notes,
                            _context.StockMovements
                                .Where(movement =>
                                    movement.StockCountId == count.Id &&
                                    movement.StockCountLineId == line.Id &&
                                    movement.InventoryId == line.InventoryId)
                                .Select(movement => (Guid?)movement.Id)
                                .FirstOrDefault()))
                        .ToList()))
                .SingleOrDefaultAsync(cancellationToken);
        }
    }
}
