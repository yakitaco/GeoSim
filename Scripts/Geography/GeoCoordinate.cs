using System;

namespace GeoSim.Geography
{
    /// <summary>
    /// Represents an immutable WGS84 geodetic coordinate with ellipsoidal height.
    /// </summary>
    public sealed class GeoCoordinate : IEquatable<GeoCoordinate>
    {
        /// <summary>
        /// Initializes a coordinate and normalizes its longitude.
        /// </summary>
        /// <param name="latitudeDegrees">Latitude in degrees, within [-90, 90].</param>
        /// <param name="longitudeDegrees">Finite longitude in degrees.</param>
        /// <param name="ellipsoidalHeightMeters">Finite WGS84 ellipsoidal height in meters.</param>
        /// <exception cref="ArgumentOutOfRangeException">Latitude is outside its valid range or an input is not finite.</exception>
        public GeoCoordinate(double latitudeDegrees, double longitudeDegrees, double ellipsoidalHeightMeters)
        {
            GeoMath.EnsureFinite(latitudeDegrees, nameof(latitudeDegrees));
            GeoMath.EnsureFinite(longitudeDegrees, nameof(longitudeDegrees));
            GeoMath.EnsureFinite(ellipsoidalHeightMeters, nameof(ellipsoidalHeightMeters));

            if (latitudeDegrees < -90.0 || latitudeDegrees > 90.0)
            {
                throw new ArgumentOutOfRangeException(nameof(latitudeDegrees), "Latitude must be within [-90, 90].");
            }

            LatitudeDegrees = latitudeDegrees == 0.0 ? 0.0 : latitudeDegrees;
            LongitudeDegrees = GeoMath.NormalizeLongitudeDegrees(longitudeDegrees);
            EllipsoidalHeightMeters = ellipsoidalHeightMeters == 0.0 ? 0.0 : ellipsoidalHeightMeters;
        }

        /// <summary>
        /// Gets the geodetic latitude in degrees.
        /// </summary>
        public double LatitudeDegrees { get; }

        /// <summary>
        /// Gets the normalized longitude in degrees.
        /// </summary>
        public double LongitudeDegrees { get; }

        /// <summary>
        /// Gets the WGS84 ellipsoidal height in meters.
        /// </summary>
        public double EllipsoidalHeightMeters { get; }

        /// <inheritdoc />
        public bool Equals(GeoCoordinate other)
        {
            return !ReferenceEquals(other, null)
                && LatitudeDegrees.Equals(other.LatitudeDegrees)
                && LongitudeDegrees.Equals(other.LongitudeDegrees)
                && EllipsoidalHeightMeters.Equals(other.EllipsoidalHeightMeters);
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as GeoCoordinate);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            unchecked
            {
                int hashCode = LatitudeDegrees.GetHashCode();
                hashCode = (hashCode * 397) ^ LongitudeDegrees.GetHashCode();
                hashCode = (hashCode * 397) ^ EllipsoidalHeightMeters.GetHashCode();
                return hashCode;
            }
        }
    }
}
