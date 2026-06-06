using System;

namespace GeoSim.Geography
{
    /// <summary>
    /// Represents an East-North-Up coordinate in meters.
    /// </summary>
    public sealed class EnuCoordinate
    {
        /// <summary>
        /// Initializes a finite ENU coordinate.
        /// </summary>
        /// <param name="eastMeters">East component in meters.</param>
        /// <param name="northMeters">North component in meters.</param>
        /// <param name="upMeters">Up component in meters.</param>
        /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
        public EnuCoordinate(double eastMeters, double northMeters, double upMeters)
        {
            GeoMath.EnsureFinite(eastMeters, nameof(eastMeters));
            GeoMath.EnsureFinite(northMeters, nameof(northMeters));
            GeoMath.EnsureFinite(upMeters, nameof(upMeters));
            EastMeters = eastMeters;
            NorthMeters = northMeters;
            UpMeters = upMeters;
        }

        /// <summary>Gets the east component in meters.</summary>
        public double EastMeters { get; }

        /// <summary>Gets the north component in meters.</summary>
        public double NorthMeters { get; }

        /// <summary>Gets the up component in meters.</summary>
        public double UpMeters { get; }
    }
}
