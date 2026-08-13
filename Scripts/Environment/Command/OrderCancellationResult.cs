namespace GeoSim.Environment.Command
{
    /// <summary>Contains a typed result for one Order cancellation request.</summary>
    public sealed class OrderCancellationResult
    {
        internal OrderCancellationResult(OrderCancellationStatus status)
        {
            Status = status;
        }

        /// <summary>Gets the immediate cancellation status.</summary>
        public OrderCancellationStatus Status { get; }
    }

    /// <summary>Defines immediate cancellation command outcomes.</summary>
    public enum OrderCancellationStatus
    {
        Queued,
        UnknownOrder,
        InvalidReason,
        Disposed
    }
}
