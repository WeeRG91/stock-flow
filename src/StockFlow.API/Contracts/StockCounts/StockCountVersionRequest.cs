using System.ComponentModel.DataAnnotations;

namespace StockFlow.API.Contracts.StockCounts
{
    public sealed class StockCountVersionRequest : IValidatableObject
    {
        [Required]
        public Guid? ExpectedVersion { get; init; }

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (ExpectedVersion == Guid.Empty)
            {
                yield return new ValidationResult(
                    "Expected count version must not be empty.",
                    new[] { nameof(ExpectedVersion) });
            }
        }
    }
}
