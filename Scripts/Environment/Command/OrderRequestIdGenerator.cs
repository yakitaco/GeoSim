namespace GeoSim.Environment.Command
{
    /// <summary>Issues monotonic World-local request identifiers.</summary>
    public sealed class OrderRequestIdGenerator
    {
        private ulong _lastIssued;

        /// <summary>Issues the next identifier, starting at one.</summary>
        public OrderRequestId NextId()
        {
            if (_lastIssued == ulong.MaxValue)
            {
                throw new System.OverflowException("Request identifier space is exhausted.");
            }

            return new OrderRequestId(++_lastIssued);
        }
    }
}
