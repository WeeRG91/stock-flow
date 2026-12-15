using StockFlow.Domain.Enums;

namespace StockFlow.Application.StockCounts
{
    public sealed record StockCountDetailsDto(
        Guid Id,
        Guid WarehouseId,
        string WarehouseCode,
        string WarehouseName,
        string Reference,
        StockCountStatus Status,
        DateTimeOffset CreatedAt,
        Guid CreatedByUserId,
        DateTimeOffset? SubmittedAt,
        Guid? SubmittedByUserId,
        DateTimeOffset? ReviewedAt,
        Guid? ReviewedByUserId,
        string? ReviewReason,
        DateTimeOffset? AppliedAt,
        Guid? AppliedByUserId,
        Guid Version,
        IReadOnlyList<StockCountLineDto> Lines);
}
