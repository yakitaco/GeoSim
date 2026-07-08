using System;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Identifies one sensor return by sensor, observation tick, and ray index.</summary>
    public readonly struct ObservationId : IEquatable<ObservationId>, IComparable<ObservationId>
    {
        /// <summary>Initializes an observation identifier.</summary>
        /// <param name="sensorId">Source sensor.</param>
        /// <param name="observationTickIndex">Tick when the query occurred.</param>
        /// <param name="rayIndex">Ray index within that tick.</param>
        public ObservationId(SensorId sensorId, long observationTickIndex, int rayIndex)
        {
            if (!sensorId.IsValid)
            {
                throw new ArgumentException("A valid sensor identifier is required.", nameof(sensorId));
            }

            if (observationTickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(observationTickIndex));
            }

            if (rayIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rayIndex));
            }

            SensorId = sensorId;
            ObservationTickIndex = observationTickIndex;
            RayIndex = rayIndex;
        }

        /// <summary>Gets the source sensor identifier.</summary>
        public SensorId SensorId { get; }
        /// <summary>Gets the tick in which the query occurred.</summary>
        public long ObservationTickIndex { get; }
        /// <summary>Gets the ray index within the query tick.</summary>
        public int RayIndex { get; }

        /// <inheritdoc />
        public int CompareTo(ObservationId other)
        {
            int sensorComparison = SensorId.CompareTo(other.SensorId);
            if (sensorComparison != 0)
            {
                return sensorComparison;
            }

            int tickComparison = ObservationTickIndex.CompareTo(other.ObservationTickIndex);
            return tickComparison != 0 ? tickComparison : RayIndex.CompareTo(other.RayIndex);
        }

        /// <inheritdoc />
        public bool Equals(ObservationId other)
        {
            return SensorId == other.SensorId
                && ObservationTickIndex == other.ObservationTickIndex
                && RayIndex == other.RayIndex;
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return obj is ObservationId && Equals((ObservationId)obj);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hash = SensorId.GetHashCode();
                hash = (hash * 397) ^ ObservationTickIndex.GetHashCode();
                return (hash * 397) ^ RayIndex;
            }
        }
    }
}
