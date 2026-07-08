using System;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Contains only approved scalar output from a completed Physics query.</summary>
    public sealed class RawSensorReturn
    {
        /// <summary>Initializes one classified contact return.</summary>
        public RawSensorReturn(
            SensorId sensorId,
            long tickIndex,
            int rayIndex,
            double measuredRangeMeters,
            ObservationContactCategory contactCategory)
        {
            if (!sensorId.IsValid)
            {
                throw new ArgumentException("A valid sensor identifier is required.", nameof(sensorId));
            }

            if (tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            if (rayIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(rayIndex));
            }

            if (double.IsNaN(measuredRangeMeters)
                || double.IsInfinity(measuredRangeMeters)
                || measuredRangeMeters <= 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(measuredRangeMeters));
            }

            if (!Enum.IsDefined(typeof(ObservationContactCategory), contactCategory))
            {
                throw new ArgumentOutOfRangeException(nameof(contactCategory));
            }

            SensorId = sensorId;
            TickIndex = tickIndex;
            RayIndex = rayIndex;
            MeasuredRangeMeters = measuredRangeMeters;
            ContactCategory = contactCategory;
            ReturnKind = SensorReturnKind.EntityContact;
        }

        /// <summary>Gets the source sensor.</summary>
        public SensorId SensorId { get; }
        /// <summary>Gets the query tick.</summary>
        public long TickIndex { get; }
        /// <summary>Gets the ray index within the tick.</summary>
        public int RayIndex { get; }
        /// <summary>Gets the measured scalar range in meters.</summary>
        public double MeasuredRangeMeters { get; }
        /// <summary>Gets the coarse non-identifying contact category.</summary>
        public ObservationContactCategory ContactCategory { get; }
        /// <summary>Gets the approved return type.</summary>
        public SensorReturnKind ReturnKind { get; }
    }

    /// <summary>Describes the supported scalar Physics return kind.</summary>
    public enum SensorReturnKind
    {
        EntityContact
    }
}
