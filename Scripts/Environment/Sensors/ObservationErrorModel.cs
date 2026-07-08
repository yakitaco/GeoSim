using System;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Applies configured abstract game error and creates an estimated position.</summary>
    public sealed class ObservationErrorModel
    {
        private readonly GeodesicCalculator _geodesicCalculator;

        /// <summary>Initializes the estimator with the approved geographic solver.</summary>
        /// <param name="geodesicCalculator">WGS84 geodesic calculator.</param>
        public ObservationErrorModel(GeodesicCalculator geodesicCalculator)
        {
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
        }

        /// <summary>Applies deterministic per-sensor error to one scalar query candidate.</summary>
        public ObservationErrorResult Apply(
            RawSensorReturn rawReturn,
            SensorPose sensorPose,
            double bearingDegrees,
            double elevationDegrees,
            RadarSensorSettings settings,
            IRandomStream randomStream)
        {
            if (rawReturn == null)
            {
                throw new ArgumentNullException(nameof(rawReturn));
            }

            if (sensorPose == null)
            {
                throw new ArgumentNullException(nameof(sensorPose));
            }

            if (settings == null)
            {
                throw new ArgumentNullException(nameof(settings));
            }

            if (randomStream == null)
            {
                throw new ArgumentNullException(nameof(randomStream));
            }

            EnsureFinite(bearingDegrees, nameof(bearingDegrees));
            EnsureFinite(elevationDegrees, nameof(elevationDegrees));
            if (elevationDegrees < -90.0 || elevationDegrees > 90.0)
            {
                throw new ArgumentOutOfRangeException(nameof(elevationDegrees));
            }

            if (randomStream.NextUnitDouble() < settings.DetectionFailureProbability)
            {
                return ObservationErrorResult.Suppressed(ObservationErrorStatus.DetectionFailed);
            }

            double rangeError = DrawOffset(randomStream, settings.RangeErrorMaxMeters);
            double bearingError = DrawOffset(randomStream, settings.BearingErrorMaxDegrees);
            double elevationError = DrawOffset(randomStream, settings.ElevationErrorMaxDegrees);
            double noisyRange = rawReturn.MeasuredRangeMeters + rangeError;
            if (!IsFinite(noisyRange))
            {
                return ObservationErrorResult.Suppressed(ObservationErrorStatus.InvalidMeasurement);
            }

            if (noisyRange <= 0.0)
            {
                return ObservationErrorResult.Suppressed(ObservationErrorStatus.InvalidMeasurement);
            }

            noisyRange = Math.Min(noisyRange, settings.MaxRangeMeters);
            double noisyBearing = GeoMath.NormalizeBearingDegrees(bearingDegrees + bearingError);
            double noisyElevation = Clamp(elevationDegrees + elevationError, -90.0, 90.0);
            double confidence = Clamp(
                settings.ConfidenceBase * Math.Max(0.0, 1.0 - (Math.Abs(rangeError) / settings.RangeQualityScaleMeters)),
                0.0,
                1.0);
            ObservationQuality quality = settings.RangeErrorMaxMeters > 0.0
                || settings.BearingErrorMaxDegrees > 0.0
                || settings.ElevationErrorMaxDegrees > 0.0
                || confidence < 1.0
                ? ObservationQuality.Degraded
                : ObservationQuality.Nominal;

            try
            {
                double elevationRadians = GeoMath.DegreesToRadians(noisyElevation);
                double horizontalRange = noisyRange * Math.Cos(elevationRadians);
                double destinationHeight = sensorPose.Position.EllipsoidalHeightMeters
                    + (noisyRange * Math.Sin(elevationRadians));
                GeoCoordinate estimatedPosition = _geodesicCalculator.CalculateDestination(
                    sensorPose.Position,
                    noisyBearing,
                    horizontalRange,
                    destinationHeight,
                    out _);
                return ObservationErrorResult.Created(
                    estimatedPosition,
                    noisyRange,
                    noisyBearing,
                    noisyElevation,
                    quality,
                    confidence);
            }
            catch (ArgumentException)
            {
                return ObservationErrorResult.Suppressed(ObservationErrorStatus.EstimateFailed);
            }
            catch (ArithmeticException)
            {
                return ObservationErrorResult.Suppressed(ObservationErrorStatus.EstimateFailed);
            }
        }

        private static double DrawOffset(IRandomStream randomStream, double maximumMagnitude)
        {
            return ((randomStream.NextUnitDouble() * 2.0) - 1.0) * maximumMagnitude;
        }

        private static double Clamp(double value, double minimum, double maximum)
        {
            return Math.Max(minimum, Math.Min(maximum, value));
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (!IsFinite(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "The value must be finite.");
            }
        }
    }

    /// <summary>Describes the outcome of applying configured sensor error.</summary>
    public enum ObservationErrorStatus
    {
        Created,
        DetectionFailed,
        InvalidMeasurement,
        EstimateFailed
    }

    /// <summary>Contains an observation estimate or an explicit suppression outcome.</summary>
    public sealed class ObservationErrorResult
    {
        private ObservationErrorResult(
            ObservationErrorStatus status,
            GeoCoordinate estimatedPosition,
            double measuredRangeMeters,
            double measuredBearingDegrees,
            double measuredElevationDegrees,
            ObservationQuality quality,
            double confidence)
        {
            Status = status;
            EstimatedPosition = estimatedPosition;
            MeasuredRangeMeters = measuredRangeMeters;
            MeasuredBearingDegrees = measuredBearingDegrees;
            MeasuredElevationDegrees = measuredElevationDegrees;
            Quality = quality;
            Confidence = confidence;
        }

        /// <summary>Gets the outcome status.</summary>
        public ObservationErrorStatus Status { get; }
        /// <summary>Gets the estimated position when created.</summary>
        public GeoCoordinate EstimatedPosition { get; }
        /// <summary>Gets the measured range in meters when created.</summary>
        public double MeasuredRangeMeters { get; }
        /// <summary>Gets the measured bearing in degrees when created.</summary>
        public double MeasuredBearingDegrees { get; }
        /// <summary>Gets the measured elevation in degrees when created.</summary>
        public double MeasuredElevationDegrees { get; }
        /// <summary>Gets the abstract quality tier.</summary>
        public ObservationQuality Quality { get; }
        /// <summary>Gets generic game confidence metadata.</summary>
        public double Confidence { get; }

        internal static ObservationErrorResult Created(
            GeoCoordinate estimatedPosition,
            double measuredRangeMeters,
            double measuredBearingDegrees,
            double measuredElevationDegrees,
            ObservationQuality quality,
            double confidence)
        {
            return new ObservationErrorResult(
                ObservationErrorStatus.Created,
                estimatedPosition,
                measuredRangeMeters,
                measuredBearingDegrees,
                measuredElevationDegrees,
                quality,
                confidence);
        }

        internal static ObservationErrorResult Suppressed(ObservationErrorStatus status)
        {
            return new ObservationErrorResult(status, null, 0.0, 0.0, 0.0, ObservationQuality.Nominal, 0.0);
        }
    }
}
