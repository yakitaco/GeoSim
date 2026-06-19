using GeoSim.Core;

namespace GeoSim.Domain.Entities
{
    /// <summary>Reports a queued entity lifecycle transition.</summary>
    public sealed class EntityLifecycleChangedEvent : ISimulationEvent
    {
        internal EntityLifecycleChangedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId entityId,
            EntityLifecycleState state)
        {
            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            EntityId = entityId;
            State = state;
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get { return EntityId; } }
        /// <summary>Gets the affected entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the new lifecycle state.</summary>
        public EntityLifecycleState State { get; }
    }
}
