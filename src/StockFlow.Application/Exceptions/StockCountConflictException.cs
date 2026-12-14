namespace StockFlow.Application.Exceptions
{
    public sealed class StockCountConflictException : Exception
    {
        public Guid StockCountId { get; }
        public StockCountConflictException(
            Guid stockCountId,
            string message)
            : base(message)
        {
            StockCountId = stockCountId;
        }
    }
}
