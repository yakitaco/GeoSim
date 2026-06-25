using System;

namespace GeoSim.Domain.Entities
{
    /// <summary>Provides deterministic creation time and source-definition metadata.</summary>
    public sealed class EntityCreationContext
    {
        /// <summary>Initializes entity creation metadata.</summary>
        /// <param name="tickIndex">Non-negative simulation tick.</param>
        /// <param name="simulationTimeSeconds">Finite non-negative simulation time in seconds.</param>
        /// <param name="configurationId">Definition identifier used to create the entity.</param>
        public EntityCreationContext(long tickIndex, double simulationTimeSeconds, EntityDefinitionId configurationId)
        {
            if (tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            if (double.IsNaN(simulationTimeSeconds) || double.IsInfinity(simulationTimeSeconds) || simulationTimeSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(simulationTimeSeconds));
            }

            if (!configurationId.IsValid)
            {
                throw new ArgumentOutOfRangeException(nameof(configurationId));
            }

            TickIndex = tickIndex;
            SimulationTimeSeconds = simulationTimeSeconds;
            ConfigurationId = configurationId;
        }

        /// <summary>Gets the simulation tick at creation.</summary>
        public long TickIndex { get; }

        /// <summary>Gets the simulation time in seconds at creation.</summary>
        public double SimulationTimeSeconds { get; }

        /// <summary>Gets the stable entity definition identifier.</summary>
        public EntityDefinitionId ConfigurationId { get; }
    }
}
