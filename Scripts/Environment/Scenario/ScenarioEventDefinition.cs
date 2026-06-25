namespace GeoSim.Domain.Scenario
{
    /// <summary>Classifies deterministic scenario actions.</summary>
    public enum ScenarioEventKind
    {
        PauseMovement,
        ResumeMovement,
        CancelMovement,
        EndScenario
    }

    /// <summary>Defines one integer-tick scenario action.</summary>
    public sealed class ScenarioEventDefinition
    {
        /// <summary>Initializes a scenario event definition.</summary>
        public ScenarioEventDefinition(
            string eventId,
            long dueTick,
            int sequence,
            ScenarioEventKind kind,
            string instanceKey = null)
        {
            EventId = eventId;
            DueTick = dueTick;
            Sequence = sequence;
            Kind = kind;
            InstanceKey = instanceKey;
        }

        /// <summary>Gets the stable event identifier.</summary>
        public string EventId { get; }

        /// <summary>Gets the scenario-relative due tick.</summary>
        public long DueTick { get; }

        /// <summary>Gets the unique order among events due at the same tick.</summary>
        public int Sequence { get; }

        /// <summary>Gets the action kind.</summary>
        public ScenarioEventKind Kind { get; }

        /// <summary>Gets the target instance key, or null for EndScenario.</summary>
        public string InstanceKey { get; }
    }
}
