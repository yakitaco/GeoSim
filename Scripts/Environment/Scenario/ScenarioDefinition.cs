using System;
using System.Collections.Generic;
using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Contains immutable scenario-authored definitions and schedules.</summary>
    public sealed class ScenarioDefinition
    {
        /// <summary>Initializes scenario data with defensive immutable collection copies.</summary>
        public ScenarioDefinition(
            int schemaVersion,
            string scenarioId,
            string displayName,
            GeoCoordinate geographicReferenceOrigin,
            bool requiresTerrain,
            IEnumerable<ScenarioEntityDefinition> entityDefinitions,
            IEnumerable<MovementProfileDefinition> movementProfiles,
            IEnumerable<ScenarioEntityInstance> entityInstances,
            IEnumerable<ScenarioEventDefinition> events,
            ScenarioEndCondition endCondition)
        {
            SchemaVersion = schemaVersion;
            ScenarioId = scenarioId;
            DisplayName = displayName;
            GeographicReferenceOrigin = geographicReferenceOrigin;
            RequiresTerrain = requiresTerrain;
            EntityDefinitions = Copy(entityDefinitions, nameof(entityDefinitions));
            MovementProfiles = Copy(movementProfiles, nameof(movementProfiles));
            EntityInstances = Copy(entityInstances, nameof(entityInstances));
            Events = Copy(events, nameof(events));
            EndCondition = endCondition;
        }

        /// <summary>Gets the scenario schema version.</summary>
        public int SchemaVersion { get; }

        /// <summary>Gets the stable scenario identifier.</summary>
        public string ScenarioId { get; }

        /// <summary>Gets the human-readable scenario name.</summary>
        public string DisplayName { get; }

        /// <summary>Gets the immutable WGS84 origin for this World.</summary>
        public GeoCoordinate GeographicReferenceOrigin { get; }

        /// <summary>Gets whether all placement and path points require terrain coverage.</summary>
        public bool RequiresTerrain { get; }

        /// <summary>Gets ordered entity definitions.</summary>
        public IReadOnlyList<ScenarioEntityDefinition> EntityDefinitions { get; }

        /// <summary>Gets ordered movement profiles.</summary>
        public IReadOnlyList<MovementProfileDefinition> MovementProfiles { get; }

        /// <summary>Gets ordered entity instances.</summary>
        public IReadOnlyList<ScenarioEntityInstance> EntityInstances { get; }

        /// <summary>Gets ordered scheduled events.</summary>
        public IReadOnlyList<ScenarioEventDefinition> Events { get; }

        /// <summary>Gets the scenario completion condition.</summary>
        public ScenarioEndCondition EndCondition { get; }

        private static IReadOnlyList<T> Copy<T>(IEnumerable<T> values, string parameterName)
        {
            if (values == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            return new List<T>(values).AsReadOnly();
        }
    }
}
