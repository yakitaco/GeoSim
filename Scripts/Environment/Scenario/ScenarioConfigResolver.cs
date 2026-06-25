using System;
using GeoSim.Configuration;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Creates an effective startup configuration using a selected Scenario origin.</summary>
    public sealed class ScenarioConfigResolver
    {
        /// <summary>Copies the persisted configuration and applies the authored Scenario origin.</summary>
        public GeoSimConfig Resolve(GeoSimConfig source, ScenarioDefinition definition)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (source.Scenario == null
                || !source.Scenario.Enabled
                || !string.Equals(source.Scenario.SelectedScenarioId, definition.ScenarioId, StringComparison.Ordinal))
            {
                throw new ArgumentException("The loaded Scenario does not match the active Scenario selection.", nameof(definition));
            }

            GeoSimConfig effective = source.Copy();
            effective.Geography.ReferenceOrigin = definition.GeographicReferenceOrigin;
            return effective;
        }
    }
}
