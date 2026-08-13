namespace GeoSim.Environment.Engagement
{
    /// <summary>Describes one scripted game result for an already launched Order.</summary>
    public sealed class ScenarioOutcomeOverride
    {
        public ScenarioOutcomeOverride(ScenarioOutcomeKind kind, string reasonCode)
        {
            Kind = kind;
            ReasonCode = reasonCode ?? string.Empty;
        }

        /// <summary>Gets the scripted result kind.</summary>
        public ScenarioOutcomeKind Kind { get; }
        /// <summary>Gets the scripted reason code.</summary>
        public string ReasonCode { get; }
    }

    /// <summary>Defines supported Scenario-provided game outcome overrides.</summary>
    public enum ScenarioOutcomeKind
    {
        Success,
        Failure,
        Indeterminate
    }
}
