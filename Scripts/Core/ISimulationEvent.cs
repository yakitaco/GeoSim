namespace GeoSim.Core
{
    /// <summary>
    /// Defines the common deterministic metadata required by simulation events.
    /// </summary>
    public interface ISimulationEvent
    {
        /// <summary>Gets the world-local event identifier.</summary>
        SimulationEventId EventId { get; }

        /// <summary>Gets the tick in which the event occurred.</summary>
        long TickIndex { get; }

        /// <summary>Gets simulation time in seconds when the event occurred.</summary>
        double OccurredAtSeconds { get; }

        /// <summary>Gets the optional entity that published the event.</summary>
        EntityId? PublisherId { get; }
    }
}
