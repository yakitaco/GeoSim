namespace GeoSim.Environment.Command
{
    /// <summary>Issues monotonic World-local Engagement Order identifiers.</summary>
    public sealed class EngagementOrderIdGenerator
    {
        private ulong _lastIssued;

        /// <summary>Issues the next identifier, starting at one.</summary>
        public EngagementOrderId NextId()
        {
            if (_lastIssued == ulong.MaxValue)
            {
                throw new System.OverflowException("Engagement Order identifier space is exhausted.");
            }

            return new EngagementOrderId(++_lastIssued);
        }
    }
}
