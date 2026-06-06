using System;
using PyxisInt.GeographicLib;

namespace GeoSim.Geography
{
    /// <summary>
    /// Calculates WGS84 ellipsoidal inverse and direct geodesics.
    /// </summary>
    public sealed class GeodesicCalculator
    {
        private static readonly Geodesic Wgs84 = Geodesic.WGS84;

        /// <summary>
        /// Calculates the shortest horizontal geodesic between two coordinates.
        /// </summary>
        /// <param name="start">Start coordinate; must not be null.</param>
        /// <param name="destination">Destination coordinate; must not be null.</param>
        /// <returns>Distance and forward azimuths on the WGS84 ellipsoid.</returns>
        /// <exception cref="ArgumentNullException">An input coordinate is null.</exception>
        public GeodesicInverseResult CalculateInverse(GeoCoordinate start, GeoCoordinate destination)
        {
            if (start == null)
            {
                throw new ArgumentNullException(nameof(start));
            }

            if (destination == null)
            {
                throw new ArgumentNullException(nameof(destination));
            }

            if (AreSameSurfacePoint(start, destination))
            {
                return new GeodesicInverseResult(
                    0.0,
                    double.NaN,
                    double.NaN,
                    false,
                    GeodesicCalculationStatus.CoincidentPoints);
            }

            GeodesicData result = Wgs84.Inverse(
                start.LatitudeDegrees,
                start.LongitudeDegrees,
                destination.LatitudeDegrees,
                destination.LongitudeDegrees);

            if (!IsFinite(result.Distance)
                || !IsFinite(result.InitialAzimuth)
                || !IsFinite(result.FinalAzimuth))
            {
                return new GeodesicInverseResult(
                    double.NaN,
                    double.NaN,
                    double.NaN,
                    false,
                    GeodesicCalculationStatus.NoConvergence);
            }

            bool hasDefinedAzimuth = AreAzimuthsDefined(start, destination);
            if (!hasDefinedAzimuth)
            {
                return new GeodesicInverseResult(
                    result.Distance,
                    double.NaN,
                    double.NaN,
                    false,
                    GeodesicCalculationStatus.UndefinedAzimuth);
            }

            return new GeodesicInverseResult(
                result.Distance,
                GeoMath.NormalizeBearingDegrees(result.InitialAzimuth),
                GeoMath.NormalizeBearingDegrees(result.FinalAzimuth),
                true,
                GeodesicCalculationStatus.Success);
        }

        /// <summary>
        /// Calculates a destination along a WGS84 geodesic.
        /// </summary>
        /// <param name="start">Start coordinate; must not be null.</param>
        /// <param name="initialAzimuthDegrees">Initial forward azimuth in degrees.</param>
        /// <param name="distanceMeters">Non-negative horizontal geodesic distance in meters.</param>
        /// <param name="destinationEllipsoidalHeightMeters">Ellipsoidal height to assign to the destination.</param>
        /// <param name="terminalAzimuthDegrees">Receives the forward azimuth at the destination in degrees.</param>
        /// <returns>The destination coordinate with normalized longitude and the supplied height.</returns>
        /// <exception cref="ArgumentNullException">The start coordinate is null.</exception>
        /// <exception cref="ArgumentOutOfRangeException">An input is non-finite or the distance is negative.</exception>
        /// <exception cref="ArithmeticException">The direct calculation produces a non-finite result.</exception>
        public GeoCoordinate CalculateDestination(
            GeoCoordinate start,
            double initialAzimuthDegrees,
            double distanceMeters,
            double destinationEllipsoidalHeightMeters,
            out double terminalAzimuthDegrees)
        {
            if (start == null)
            {
                throw new ArgumentNullException(nameof(start));
            }

            GeoMath.EnsureFinite(initialAzimuthDegrees, nameof(initialAzimuthDegrees));
            GeoMath.EnsureFinite(distanceMeters, nameof(distanceMeters));
            GeoMath.EnsureFinite(destinationEllipsoidalHeightMeters, nameof(destinationEllipsoidalHeightMeters));
            if (distanceMeters < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(distanceMeters), "Distance must be non-negative.");
            }

            GeodesicData result = Wgs84.Direct(
                start.LatitudeDegrees,
                start.LongitudeDegrees,
                GeoMath.NormalizeBearingDegrees(initialAzimuthDegrees),
                distanceMeters);

            if (!IsFinite(result.Latitude2) || !IsFinite(result.Longitude2) || !IsFinite(result.FinalAzimuth))
            {
                throw new ArithmeticException("The WGS84 direct calculation produced a non-finite result.");
            }

            terminalAzimuthDegrees = GeoMath.NormalizeBearingDegrees(result.FinalAzimuth);
            return new GeoCoordinate(
                result.Latitude2,
                result.Longitude2,
                destinationEllipsoidalHeightMeters);
        }

        private static bool AreSameSurfacePoint(GeoCoordinate first, GeoCoordinate second)
        {
            if (first.LatitudeDegrees != second.LatitudeDegrees)
            {
                return false;
            }

            return Math.Abs(first.LatitudeDegrees) == 90.0
                || first.LongitudeDegrees == second.LongitudeDegrees;
        }

        private static bool AreAzimuthsDefined(GeoCoordinate start, GeoCoordinate destination)
        {
            if (Math.Abs(start.LatitudeDegrees) == 90.0
                || Math.Abs(destination.LatitudeDegrees) == 90.0)
            {
                return false;
            }

            return destination.LatitudeDegrees != -start.LatitudeDegrees
                || Math.Abs(GeoMath.NormalizeLongitudeDegrees(
                    destination.LongitudeDegrees - start.LongitudeDegrees)) != 180.0;
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
