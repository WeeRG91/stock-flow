using System.ComponentModel.DataAnnotations;

namespace StockFlow.API.Contracts.StockCounts
{
    public sealed class AddStockCountLineRequest : IValidatableObject
    {
        [Required]
        public Guid? ExpectedVersion { get; init; }

        [Required]
        public Guid? InventoryId { get; init; }

        [Required]
        public string? ExpectedInventoryVersion { get; init; }

        [Required]
        [Range(0, int.MaxValue)]
        public int? CountedQuantity { get; init; }

        [Required]
        public string? Notes { get; init; }

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (ExpectedVersion == Guid.Empty)
            {
                yield return new ValidationResult(
                    "Expected count version must not be empty.",
                    new[] { nameof(ExpectedVersion) });
            }

            if (InventoryId == Guid.Empty)
            {
                yield return new ValidationResult(
                    "Inventory ID must not be empty.",
                    new[] { nameof(InventoryId) });
            }
        }
    }
}
