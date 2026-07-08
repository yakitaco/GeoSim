using GeoSim.Core;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Records a virtual sensor lifecycle transition.</summary>
    public sealed class SensorStatusChangedEvent : ISimulationEvent
    {
        /// <summary>Initializes a lifecycle event.</summary>
        public SensorStatusChangedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            SensorId sensorId,
            SensorStatus previousStatus,
            SensorStatus currentStatus)
        {
            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            SensorId = sensorId;
            PreviousStatus = previousStatus;
            CurrentStatus = currentStatus;
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get { return null; } }
        /// <summary>Gets the affected sensor.</summary>
        public SensorId SensorId { get; }
        /// <summary>Gets the status before the transition.</summary>
        public SensorStatus PreviousStatus { get; }
        /// <summary>Gets the status after the transition.</summary>
        public SensorStatus CurrentStatus { get; }
    }
}
