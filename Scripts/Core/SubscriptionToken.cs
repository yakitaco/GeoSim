using System;

namespace GeoSim.Core
{
    /// <summary>
    /// Owns one event subscription and removes it idempotently when disposed.
    /// </summary>
    public sealed class SubscriptionToken : IDisposable
    {
        private SimulationEventBus _owner;
        private readonly long _subscriptionId;

        internal SubscriptionToken(SimulationEventBus owner, long subscriptionId)
        {
            _owner = owner;
            _subscriptionId = subscriptionId;
        }

        /// <summary>Removes the subscription. Repeated calls have no effect.</summary>
        public void Dispose()
        {
            SimulationEventBus owner = _owner;
            if (owner == null)
            {
                return;
            }

            _owner = null;
            owner.Unsubscribe(_subscriptionId);
        }
    }
}
