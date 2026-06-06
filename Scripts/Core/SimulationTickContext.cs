using System;

namespace GeoSim.Core
{
    /// <summary>
    /// Provides immutable simulation time values to one fixed-tick system invocation.
    /// </summary>
    public sealed class SimulationTickContext
    {
        internal SimulationTickContext(long tickIndex, double simulationTimeSeconds, double fixedTickSeconds)
        {
            if (tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            TickIndex = tickIndex;
            SimulationTimeSeconds = simulationTimeSeconds;
            FixedTickSeconds = fixedTickSeconds;
        }

        /// <summary>Gets the completed tick index.</summary>
        public long TickIndex { get; }

        /// <summary>Gets simulation time in seconds.</summary>
        public double SimulationTimeSeconds { get; }

        /// <summary>Gets the fixed duration of one tick in seconds.</summary>
        public double FixedTickSeconds { get; }
    }
}
