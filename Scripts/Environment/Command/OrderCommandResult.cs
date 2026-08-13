namespace GeoSim.Environment.Command
{
    /// <summary>Contains a typed result for one public Order command.</summary>
    public sealed class OrderCommandResult
    {
        internal OrderCommandResult(OrderSubmissionStatus status, EngagementOrderId orderId)
        {
            Status = status;
            OrderId = orderId;
        }

        /// <summary>Gets the immediate command status.</summary>
        public OrderSubmissionStatus Status { get; }
        /// <summary>Gets the associated Order identifier when one exists.</summary>
        public EngagementOrderId OrderId { get; }
    }
}
