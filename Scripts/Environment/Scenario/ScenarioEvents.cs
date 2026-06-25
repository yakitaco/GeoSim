using GeoSim.Core;
using GeoSim.Domain.Entities;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Provides immutable metadata shared by Scenario simulation events.</summary>
    public abstract class ScenarioSimulationEvent : ISimulationEvent
    {
        protected ScenarioSimulationEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            string scenarioId,
            EntityId? publisherId)
        {
            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            ScenarioId = scenarioId;
            PublisherId = publisherId;
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }

        /// <inheritdoc />
        public long TickIndex { get; }

        /// <inheritdoc />
        public double OccurredAtSeconds { get; }

        /// <inheritdoc />
        public EntityId? PublisherId { get; }

        /// <summary>Gets the stable Scenario identifier.</summary>
        public string ScenarioId { get; }
    }

    /// <summary>Reports that a Scenario has started.</summary>
    public sealed class ScenarioStartedEvent : ScenarioSimulationEvent
    {
        internal ScenarioStartedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId)
            : base(eventId, tickIndex, time, scenarioId, null) { }
    }

    /// <summary>Reports one Scenario entity creation.</summary>
    public sealed class EntitySpawnedEvent : ScenarioSimulationEvent
    {
        internal EntitySpawnedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            string instanceKey, EntityId entityId, EntityDefinitionId definitionId)
            : base(eventId, tickIndex, time, scenarioId, entityId)
        {
            InstanceKey = instanceKey;
            EntityId = entityId;
            DefinitionId = definitionId;
        }

        /// <summary>Gets the stable scenario instance key.</summary>
        public string InstanceKey { get; }
        /// <summary>Gets the created world entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the source entity definition identifier.</summary>
        public EntityDefinitionId DefinitionId { get; }
    }

    /// <summary>Reports movement profile activation.</summary>
    public sealed class MovementStartedEvent : ScenarioSimulationEvent
    {
        internal MovementStartedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId)
            : base(eventId, tickIndex, time, scenarioId, entityId) { EntityId = entityId; ProfileId = profileId; }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
    }

    /// <summary>Reports a reached route waypoint.</summary>
    public sealed class WaypointReachedEvent : ScenarioSimulationEvent
    {
        internal WaypointReachedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId, int waypointIndex)
            : base(eventId, tickIndex, time, scenarioId, entityId)
        {
            EntityId = entityId;
            ProfileId = profileId;
            WaypointIndex = waypointIndex;
        }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
        /// <summary>Gets the zero-based waypoint index.</summary>
        public int WaypointIndex { get; }
    }

    /// <summary>Reports a domain position update without embedding its coordinate.</summary>
    public sealed class EntityPositionChangedEvent : ScenarioSimulationEvent
    {
        internal EntityPositionChangedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId, EntityId entityId)
            : base(eventId, tickIndex, time, scenarioId, entityId) { EntityId = entityId; }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
    }

    /// <summary>Reports an accepted movement pause.</summary>
    public sealed class MovementPausedEvent : ScenarioSimulationEvent
    {
        internal MovementPausedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId)
            : base(eventId, tickIndex, time, scenarioId, entityId) { EntityId = entityId; ProfileId = profileId; }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
    }

    /// <summary>Reports an accepted movement resume.</summary>
    public sealed class MovementResumedEvent : ScenarioSimulationEvent
    {
        internal MovementResumedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId)
            : base(eventId, tickIndex, time, scenarioId, entityId) { EntityId = entityId; ProfileId = profileId; }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
    }

    /// <summary>Reports completion of a movement profile.</summary>
    public sealed class MovementCompletedEvent : ScenarioSimulationEvent
    {
        internal MovementCompletedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId)
            : base(eventId, tickIndex, time, scenarioId, entityId) { EntityId = entityId; ProfileId = profileId; }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
    }

    /// <summary>Reports cancellation of a movement profile.</summary>
    public sealed class MovementCancelledEvent : ScenarioSimulationEvent
    {
        internal MovementCancelledEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId, string reasonCode)
            : base(eventId, tickIndex, time, scenarioId, entityId)
        {
            EntityId = entityId;
            ProfileId = profileId;
            ReasonCode = reasonCode;
        }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
        /// <summary>Gets the stable cancellation reason code.</summary>
        public string ReasonCode { get; }
    }

    /// <summary>Reports a movement evaluation failure.</summary>
    public sealed class MovementFailedEvent : ScenarioSimulationEvent
    {
        internal MovementFailedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            EntityId entityId, MovementProfileId profileId, string reasonCode)
            : base(eventId, tickIndex, time, scenarioId, entityId)
        {
            EntityId = entityId;
            ProfileId = profileId;
            ReasonCode = reasonCode;
        }
        /// <summary>Gets the entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the movement profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
        /// <summary>Gets the stable failure reason code.</summary>
        public string ReasonCode { get; }
    }

    /// <summary>Reports one explicitly scheduled Scenario action.</summary>
    public sealed class ScenarioEventTriggeredEvent : ScenarioSimulationEvent
    {
        internal ScenarioEventTriggeredEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId,
            string scenarioEventId, int sequence)
            : base(eventId, tickIndex, time, scenarioId, null)
        {
            ScenarioEventId = scenarioEventId;
            Sequence = sequence;
        }
        /// <summary>Gets the stable Scenario event identifier.</summary>
        public string ScenarioEventId { get; }
        /// <summary>Gets the within-tick sequence number.</summary>
        public int Sequence { get; }
    }

    /// <summary>Reports successful Scenario completion.</summary>
    public sealed class ScenarioCompletedEvent : ScenarioSimulationEvent
    {
        internal ScenarioCompletedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId, string reasonCode)
            : base(eventId, tickIndex, time, scenarioId, null) { ReasonCode = reasonCode; }
        /// <summary>Gets the stable completion reason code.</summary>
        public string ReasonCode { get; }
    }

    /// <summary>Reports Scenario failure.</summary>
    public sealed class ScenarioFailedEvent : ScenarioSimulationEvent
    {
        internal ScenarioFailedEvent(SimulationEventId eventId, long tickIndex, double time, string scenarioId, string reasonCode)
            : base(eventId, tickIndex, time, scenarioId, null) { ReasonCode = reasonCode; }
        /// <summary>Gets the stable failure reason code.</summary>
        public string ReasonCode { get; }
    }
}
