using System;
using GeoSim.Core;
using GeoSim.Domain.Scenario;
using GeoSim.UnityAdapters.Rendering;

namespace GeoSim.UnityAdapters.Scenario
{
    /// <summary>Projects Scenario-owned truth positions into Unity views during Stage D.</summary>
    public sealed class ScenarioVisualSyncSystem : ISimulationTickSystem
    {
        private readonly ScenarioSpawner _spawner;
        private readonly EntityVisualAdapter _visualAdapter;

        /// <summary>Initializes one-way presentation synchronization.</summary>
        public ScenarioVisualSyncSystem(ScenarioSpawner spawner, EntityVisualAdapter visualAdapter)
        {
            _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
            _visualAdapter = visualAdapter ?? throw new ArgumentNullException(nameof(visualAdapter));
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.RenderSync; } }

        /// <inheritdoc />
        public int ExecutionOrder { get { return 0; } }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            SynchronizeCurrentEntities();
        }

        /// <summary>Synchronizes all currently Scenario-owned entity views.</summary>
        public void SynchronizeCurrentEntities()
        {
            var entities = _spawner.GetEntitiesSnapshot();
            for (int index = 0; index < entities.Count; index++)
            {
                if (!_visualAdapter.Create(entities[index]) && !_visualAdapter.Synchronize(entities[index]))
                {
                    throw new InvalidOperationException("Scenario entity view could not be created or synchronized.");
                }
            }
        }
    }
}
