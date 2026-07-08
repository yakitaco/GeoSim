using System;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Captures the owning Facility position and orientation for one sensor tick.</summary>
    public sealed class SensorPose
    {
        /// <summary>Initializes an immutable sensor pose.</summary>
        /// <param name="position">Own Facility geographic position.</param>
        /// <param name="headingDegrees">Heading clockwise from geodetic north.</param>
        /// <param name="mountElevationDegrees">Fixed mount elevation above the local horizontal.</param>
        public SensorPose(GeoCoordinate position, double headingDegrees, double mountElevationDegrees)
        {
            Position = position ?? throw new ArgumentNullException(nameof(position));
            EnsureFinite(headingDegrees, nameof(headingDegrees));
            EnsureFinite(mountElevationDegrees, nameof(mountElevationDegrees));
            if (mountElevationDegrees < -90.0 || mountElevationDegrees > 90.0)
            {
                throw new ArgumentOutOfRangeException(nameof(mountElevationDegrees));
            }

            HeadingDegrees = GeoMath.NormalizeBearingDegrees(headingDegrees);
            MountElevationDegrees = mountElevationDegrees;
        }

        /// <summary>Gets the owning Facility position.</summary>
        public GeoCoordinate Position { get; }
        /// <summary>Gets the normalized heading clockwise from geodetic north.</summary>
        public double HeadingDegrees { get; }
        /// <summary>Gets the fixed mount elevation above the local horizontal.</summary>
        public double MountElevationDegrees { get; }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "The value must be finite.");
            }
        }
    }
}
