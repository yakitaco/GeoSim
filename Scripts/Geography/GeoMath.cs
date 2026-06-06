using System;

namespace GeoSim.Geography
{
    /// <summary>
    /// Provides unit and angular normalization operations for geographic values.
    /// </summary>
    public static class GeoMath
    {
        /// <summary>
        /// Normalizes a finite longitude into the half-open interval [-180, 180).
        /// </summary>
        /// <param name="longitudeDegrees">Longitude in degrees.</param>
        /// <returns>The normalized longitude in degrees.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The input is not finite.</exception>
        public static double NormalizeLongitudeDegrees(double longitudeDegrees)
        {
            EnsureFinite(longitudeDegrees, nameof(longitudeDegrees));

            double normalized = longitudeDegrees % 360.0;
            if (normalized >= 180.0)
            {
                normalized -= 360.0;
            }
            else if (normalized < -180.0)
            {
                normalized += 360.0;
            }

            return normalized == 0.0 ? 0.0 : normalized;
        }

        /// <summary>
        /// Normalizes a finite bearing into the half-open interval [0, 360).
        /// </summary>
        /// <param name="bearingDegrees">Bearing in degrees.</param>
        /// <returns>The normalized bearing in degrees.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The input is not finite.</exception>
        public static double NormalizeBearingDegrees(double bearingDegrees)
        {
            EnsureFinite(bearingDegrees, nameof(bearingDegrees));

            double normalized = bearingDegrees % 360.0;
            if (normalized < 0.0)
            {
                normalized += 360.0;
            }

            return normalized == 0.0 || normalized == 360.0 ? 0.0 : normalized;
        }

        /// <summary>
        /// Converts degrees to radians.
        /// </summary>
        /// <param name="degrees">Angle in degrees.</param>
        /// <returns>Angle in radians.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The input is not finite.</exception>
        public static double DegreesToRadians(double degrees)
        {
            EnsureFinite(degrees, nameof(degrees));
            return degrees * (Math.PI / 180.0);
        }

        /// <summary>
        /// Converts radians to degrees.
        /// </summary>
        /// <param name="radians">Angle in radians.</param>
        /// <returns>Angle in degrees.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The input or result is not finite.</exception>
        public static double RadiansToDegrees(double radians)
        {
            EnsureFinite(radians, nameof(radians));
            double degrees = radians * (180.0 / Math.PI);
            EnsureFinite(degrees, nameof(radians));
            return degrees;
        }

        internal static void EnsureFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "The value must be finite.");
            }
        }
    }
}
