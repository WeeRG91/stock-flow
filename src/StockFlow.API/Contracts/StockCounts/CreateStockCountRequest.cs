using System.ComponentModel.DataAnnotations;

namespace StockFlow.API.Contracts.StockCounts
{
    public sealed class CreateStockCountRequest : IValidatableObject
    {
        [Required]
        public Guid? WarehouseId { get; init; }

        [Required]
        public string? Reference { get; init; }

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (WarehouseId == Guid.Empty)
            {
                yield return new ValidationResult(
                    "Warehouse ID must not be empty.",
                    new[] { nameof(WarehouseId) });
            }
        }
    }
}
