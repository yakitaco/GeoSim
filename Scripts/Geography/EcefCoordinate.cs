using System;

namespace GeoSim.Geography
{
    /// <summary>
    /// Represents an Earth-Centered, Earth-Fixed coordinate in meters.
    /// </summary>
    public sealed class EcefCoordinate
    {
        /// <summary>
        /// Initializes a finite ECEF coordinate.
        /// </summary>
        /// <param name="xMeters">X component in meters.</param>
        /// <param name="yMeters">Y component in meters.</param>
        /// <param name="zMeters">Z component in meters.</param>
        /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
        public EcefCoordinate(double xMeters, double yMeters, double zMeters)
        {
            GeoMath.EnsureFinite(xMeters, nameof(xMeters));
            GeoMath.EnsureFinite(yMeters, nameof(yMeters));
            GeoMath.EnsureFinite(zMeters, nameof(zMeters));
            XMeters = xMeters;
            YMeters = yMeters;
            ZMeters = zMeters;
        }

        /// <summary>Gets the ECEF X component in meters.</summary>
        public double XMeters { get; }

        /// <summary>Gets the ECEF Y component in meters.</summary>
        public double YMeters { get; }

        /// <summary>Gets the ECEF Z component in meters.</summary>
        public double ZMeters { get; }
    }
}
