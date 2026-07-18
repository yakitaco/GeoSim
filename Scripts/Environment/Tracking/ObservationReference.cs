using System;
using GeoSim.Domain.Sensors;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Identifies one bounded Observation history entry without retaining its payload.</summary>
    public sealed class ObservationReference
    {
        /// <summary>Initializes an immutable Observation provenance reference.</summary>
        /// <param name="observationId">Stable source Observation identifier.</param>
        /// <param name="observedAtSeconds">Finite non-negative source simulation time.</param>
        public ObservationReference(ObservationId observationId, double observedAtSeconds)
        {
            if (!observationId.SensorId.IsValid)
            {
                throw new ArgumentException("A valid Observation identifier is required.", nameof(observationId));
            }

            if (double.IsNaN(observedAtSeconds) || double.IsInfinity(observedAtSeconds) || observedAtSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(observedAtSeconds));
            }

            ObservationId = observationId;
            ObservedAtSeconds = observedAtSeconds;
        }

        /// <summary>Gets the stable Observation identifier.</summary>
        public ObservationId ObservationId { get; }

        /// <summary>Gets the source sensor identifier.</summary>
        public SensorId SensorId { get { return ObservationId.SensorId; } }

        /// <summary>Gets the simulation time when the Observation was measured.</summary>
        public double ObservedAtSeconds { get; }
    }
}
