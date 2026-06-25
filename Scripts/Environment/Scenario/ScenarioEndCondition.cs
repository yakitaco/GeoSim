namespace GeoSim.Domain.Scenario
{
    /// <summary>Classifies scenario completion conditions.</summary>
    public enum ScenarioEndConditionKind
    {
        ExplicitEvent,
        AllMovementProfilesTerminal,
        AtTick
    }

    /// <summary>Defines the completion rule for one scenario.</summary>
    public sealed class ScenarioEndCondition
    {
        /// <summary>Initializes a scenario end condition.</summary>
        public ScenarioEndCondition(ScenarioEndConditionKind kind, long dueTick = 0)
        {
            Kind = kind;
            DueTick = dueTick;
        }

        /// <summary>Gets the completion rule kind.</summary>
        public ScenarioEndConditionKind Kind { get; }

        /// <summary>Gets the scenario-relative completion tick for AtTick.</summary>
        public long DueTick { get; }
    }
}
