namespace GeoSim.Domain.Scenario
{
    /// <summary>Defines one scenario-authored entity configuration reference.</summary>
    public sealed class ScenarioEntityDefinition
    {
        /// <summary>Initializes the definition data.</summary>
        public ScenarioEntityDefinition(string definitionId, string kind, string displayName, string displayKey)
        {
            DefinitionId = definitionId;
            Kind = kind;
            DisplayName = displayName;
            DisplayKey = displayKey;
        }

        /// <summary>Gets the stable definition identifier.</summary>
        public string DefinitionId { get; }

        /// <summary>Gets the entity kind name.</summary>
        public string Kind { get; }

        /// <summary>Gets the authored display name.</summary>
        public string DisplayName { get; }

        /// <summary>Gets the stable presentation key.</summary>
        public string DisplayKey { get; }
    }
}
