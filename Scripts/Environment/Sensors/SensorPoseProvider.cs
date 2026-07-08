using System;
using GeoSim.Domain.Entities;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Captures only the Facility pose owned by one virtual sensor.</summary>
    public sealed class SensorPoseProvider
    {
        private readonly FacilityEntity _facility;
        private readonly double _mountElevationDegrees;

        /// <summary>Initializes a provider bound to the sensor's own Facility.</summary>
        /// <param name="facility">Facility owned by the configured sensor instance.</param>
        /// <param name="mountElevationDegrees">Fixed mount elevation above the local horizontal.</param>
        public SensorPoseProvider(FacilityEntity facility, double mountElevationDegrees = 0.0)
        {
            _facility = facility ?? throw new ArgumentNullException(nameof(facility));
            if (double.IsNaN(mountElevationDegrees)
                || double.IsInfinity(mountElevationDegrees)
                || mountElevationDegrees < -90.0
                || mountElevationDegrees > 90.0)
            {
                throw new ArgumentOutOfRangeException(nameof(mountElevationDegrees));
            }

            _mountElevationDegrees = mountElevationDegrees;
        }

        /// <summary>Captures the owning Facility's current position and heading.</summary>
        /// <returns>An immutable pose snapshot.</returns>
        public SensorPose Capture()
        {
            return new SensorPose(_facility.Position, _facility.HeadingDegrees, _mountElevationDegrees);
        }
    }
}
