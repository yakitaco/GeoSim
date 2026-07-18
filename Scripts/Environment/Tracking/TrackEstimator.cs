using System;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Performs deterministic, non-predictive geodesic estimate updates.</summary>
    public sealed class TrackEstimator
    {
        private readonly GeodesicCalculator _geodesicCalculator;

        /// <summary>Initializes pure geographic estimate calculations.</summary>
        public TrackEstimator(GeodesicCalculator geodesicCalculator)
        {
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
        }

        /// <summary>Attempts to compute horizontal-plus-height separation in meters.</summary>
        public bool TryCalculateSeparation(GeoCoordinate first, GeoCoordinate second, out double separationMeters)
        {
            if (first == null)
            {
                throw new ArgumentNullException(nameof(first));
            }

            if (second == null)
            {
                throw new ArgumentNullException(nameof(second));
            }

            separationMeters = 0.0;
            GeodesicInverseResult inverse = _geodesicCalculator.CalculateInverse(first, second);
            double horizontalMeters;
            if (inverse.Status == GeodesicCalculationStatus.CoincidentPoints)
            {
                horizontalMeters = 0.0;
            }
            else if (inverse.Status == GeodesicCalculationStatus.Success)
            {
                horizontalMeters = inverse.DistanceMeters;
            }
            else
            {
                return false;
            }

            double heightMeters = second.EllipsoidalHeightMeters - first.EllipsoidalHeightMeters;
            separationMeters = Math.Sqrt((horizontalMeters * horizontalMeters) + (heightMeters * heightMeters));
            return IsFinite(separationMeters);
        }

        /// <summary>Attempts to blend two coordinates along their WGS84 geodesic.</summary>
        public bool TryBlend(
            GeoCoordinate previous,
            GeoCoordinate observation,
            double smoothingAlpha,
            out GeoCoordinate estimate)
        {
            if (previous == null)
            {
                throw new ArgumentNullException(nameof(previous));
            }

            if (observation == null)
            {
                throw new ArgumentNullException(nameof(observation));
            }

            if (!IsFinite(smoothingAlpha) || smoothingAlpha < 0.0 || smoothingAlpha > 1.0)
            {
                throw new ArgumentOutOfRangeException(nameof(smoothingAlpha));
            }

            estimate = null;
            double height = previous.EllipsoidalHeightMeters * (1.0 - smoothingAlpha)
                + observation.EllipsoidalHeightMeters * smoothingAlpha;
            if (!IsFinite(height))
            {
                return false;
            }

            if (smoothingAlpha == 0.0)
            {
                estimate = new GeoCoordinate(
                    previous.LatitudeDegrees,
                    previous.LongitudeDegrees,
                    height);
                return true;
            }

            if (smoothingAlpha == 1.0)
            {
                estimate = new GeoCoordinate(
                    observation.LatitudeDegrees,
                    observation.LongitudeDegrees,
                    height);
                return true;
            }

            GeodesicInverseResult inverse = _geodesicCalculator.CalculateInverse(previous, observation);
            if (inverse.Status == GeodesicCalculationStatus.CoincidentPoints)
            {
                estimate = new GeoCoordinate(previous.LatitudeDegrees, previous.LongitudeDegrees, height);
                return true;
            }

            if (inverse.Status != GeodesicCalculationStatus.Success)
            {
                return false;
            }

            try
            {
                double ignoredTerminalAzimuth;
                estimate = _geodesicCalculator.CalculateDestination(
                    previous,
                    inverse.InitialAzimuthDegrees,
                    inverse.DistanceMeters * smoothingAlpha,
                    height,
                    out ignoredTerminalAzimuth);
                return true;
            }
            catch (ArithmeticException)
            {
                estimate = null;
                return false;
            }
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
