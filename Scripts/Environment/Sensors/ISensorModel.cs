using System;
using System.Collections.Generic;
using GeoSim.Core;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Defines the lifecycle and per-tick query contract for a virtual sensor.</summary>
    public interface ISensorModel : IDisposable
    {
        /// <summary>Gets the stable sensor identifier.</summary>
        SensorId Id { get; }
        /// <summary>Gets the current lifecycle status.</summary>
        SensorStatus Status { get; }
        /// <summary>Gets the immutable observations published during the latest tick.</summary>
        IReadOnlyList<ISensorObservation> LatestObservations { get; }
        /// <summary>Enables or disables the sensor.</summary>
        void SetEnabled(bool enabled);
        /// <summary>Collects due query results for one simulation tick.</summary>
        void CollectQueryResults(SimulationTickContext context);
    }
}
