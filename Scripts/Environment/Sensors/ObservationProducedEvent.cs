using GeoSim.Core;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Records publication of one immutable sensor observation.</summary>
    public sealed class ObservationProducedEvent : ISimulationEvent
    {
        /// <summary>Initializes an observation publication event.</summary>
        public ObservationProducedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            RadarObservation observation)
        {
            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            Observation = observation ?? throw new System.ArgumentNullException(nameof(observation));
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get { return null; } }
        /// <summary>Gets the immutable estimated observation.</summary>
        public RadarObservation Observation { get; }
    }
}
