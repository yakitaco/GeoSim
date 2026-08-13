using GeoSim.Environment.Command;

namespace GeoSim.Environment.Engagement
{
    /// <summary>Consumes a one-shot Scenario outcome instruction keyed by Order identity.</summary>
    public interface IScenarioEngagementOutcomeProvider
    {
        /// <summary>Attempts to consume the configured override for one launched Order.</summary>
        bool TryConsumeOverride(EngagementOrderId orderId, out ScenarioOutcomeOverride outcome);
    }
}
