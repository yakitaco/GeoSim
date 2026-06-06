using System;

namespace GeoSim.Geography
{
    /// <summary>
    /// Converts WGS84 geodetic coordinates to a fixed local ENU frame.
    /// </summary>
    public sealed class GeoReference
    {
        private const double Wgs84SemiMajorAxisMeters = 6378137.0;
        private const double Wgs84InverseFlattening = 298.257223563;
        private static readonly double Flattening = 1.0 / Wgs84InverseFlattening;
        private static readonly double EccentricitySquared = Flattening * (2.0 - Flattening);

        private readonly EcefCoordinate _originEcef;
        private readonly double _sinLatitude;
        private readonly double _cosLatitude;
        private readonly double _sinLongitude;
        private readonly double _cosLongitude;

        /// <summary>
        /// Initializes a fixed local frame at the supplied WGS84 origin.
        /// </summary>
        /// <param name="origin">Reference origin; must not be null.</param>
        /// <exception cref="ArgumentNullException">The origin is null.</exception>
        public GeoReference(GeoCoordinate origin)
        {
            Origin = origin ?? throw new ArgumentNullException(nameof(origin));

            double latitudeRadians = GeoMath.DegreesToRadians(origin.LatitudeDegrees);
            double longitudeRadians = GeoMath.DegreesToRadians(origin.LongitudeDegrees);
            _sinLatitude = Math.Sin(latitudeRadians);
            _cosLatitude = Math.Cos(latitudeRadians);
            _sinLongitude = Math.Sin(longitudeRadians);
            _cosLongitude = Math.Cos(longitudeRadians);
            _originEcef = ToEcef(origin);
        }

        /// <summary>
        /// Gets the immutable WGS84 origin of this local frame.
        /// </summary>
        public GeoCoordinate Origin { get; }

        /// <summary>
        /// Converts a WGS84 coordinate to the origin's local ENU frame.
        /// </summary>
        /// <param name="coordinate">Coordinate to convert; must not be null.</param>
        /// <returns>ENU coordinate in meters.</returns>
        /// <exception cref="ArgumentNullException">The coordinate is null.</exception>
        /// <exception cref="ArithmeticException">The conversion produces a non-finite result.</exception>
        public EnuCoordinate ToEnu(GeoCoordinate coordinate)
        {
            if (coordinate == null)
            {
                throw new ArgumentNullException(nameof(coordinate));
            }

            if (Origin.Equals(coordinate))
            {
                return new EnuCoordinate(0.0, 0.0, 0.0);
            }

            EcefCoordinate ecef = ToEcef(coordinate);
            double deltaX = ecef.XMeters - _originEcef.XMeters;
            double deltaY = ecef.YMeters - _originEcef.YMeters;
            double deltaZ = ecef.ZMeters - _originEcef.ZMeters;

            double east = -_sinLongitude * deltaX + _cosLongitude * deltaY;
            double north = -_sinLatitude * _cosLongitude * deltaX
                - _sinLatitude * _sinLongitude * deltaY
                + _cosLatitude * deltaZ;
            double up = _cosLatitude * _cosLongitude * deltaX
                + _cosLatitude * _sinLongitude * deltaY
                + _sinLatitude * deltaZ;

            if (!IsFinite(east) || !IsFinite(north) || !IsFinite(up))
            {
                throw new ArithmeticException("The WGS84 to ENU conversion produced a non-finite result.");
            }

            return new EnuCoordinate(east, north, up);
        }

        private static EcefCoordinate ToEcef(GeoCoordinate coordinate)
        {
            double latitude = GeoMath.DegreesToRadians(coordinate.LatitudeDegrees);
            double longitude = GeoMath.DegreesToRadians(coordinate.LongitudeDegrees);
            double sinLatitude = Math.Sin(latitude);
            double cosLatitude = Math.Cos(latitude);
            double sinLongitude = Math.Sin(longitude);
            double cosLongitude = Math.Cos(longitude);
            double primeVerticalRadius = Wgs84SemiMajorAxisMeters
                / Math.Sqrt(1.0 - EccentricitySquared * sinLatitude * sinLatitude);
            double height = coordinate.EllipsoidalHeightMeters;

            return new EcefCoordinate(
                (primeVerticalRadius + height) * cosLatitude * cosLongitude,
                (primeVerticalRadius + height) * cosLatitude * sinLongitude,
                (primeVerticalRadius * (1.0 - EccentricitySquared) + height) * sinLatitude);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
