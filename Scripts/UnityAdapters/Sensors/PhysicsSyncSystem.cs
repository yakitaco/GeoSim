using System;
using GeoSim.Core;
using UnityEngine;
using SimulationStage = GeoSim.Core.SimulationStage;

namespace GeoSim.UnityAdapters.Sensors
{
    /// <summary>Synchronizes Unity transforms once before sensor Physics queries.</summary>
    public sealed class PhysicsSyncSystem : ISimulationTickSystem
    {
        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.PhysicsSync; } }
        /// <inheritdoc />
        public int ExecutionOrder { get { return 0; } }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            Physics.SyncTransforms();
        }
    }
}
