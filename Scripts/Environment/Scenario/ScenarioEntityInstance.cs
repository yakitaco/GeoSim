using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Defines one scenario-owned entity instance and its spawn timing.</summary>
    public sealed class ScenarioEntityInstance
    {
        /// <summary>Initializes an entity instance definition.</summary>
        public ScenarioEntityInstance(
            string instanceKey,
            string definitionId,
            GeoCoordinate initialPosition,
            bool groundSnap,
            long spawnTick,
            string movementProfileId = null,
            long movementStartDelayTicks = 0)
        {
            InstanceKey = instanceKey;
            DefinitionId = definitionId;
            InitialPosition = initialPosition;
            GroundSnap = groundSnap;
            SpawnTick = spawnTick;
            MovementProfileId = movementProfileId;
            MovementStartDelayTicks = movementStartDelayTicks;
        }

        /// <summary>Gets the stable instance key.</summary>
        public string InstanceKey { get; }

        /// <summary>Gets the referenced entity definition identifier.</summary>
        public string DefinitionId { get; }

        /// <summary>Gets the authoritative initial WGS84 position.</summary>
        public GeoCoordinate InitialPosition { get; }

        /// <summary>Gets whether a facility starts at queried terrain height.</summary>
        public bool GroundSnap { get; }

        /// <summary>Gets the scenario-relative spawn tick.</summary>
        public long SpawnTick { get; }

        /// <summary>Gets the optional movement profile identifier.</summary>
        public string MovementProfileId { get; }

        /// <summary>Gets the delay from spawn until movement starts.</summary>
        public long MovementStartDelayTicks { get; }
    }
}
