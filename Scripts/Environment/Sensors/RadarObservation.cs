using System;
using GeoSim.Geography;

namespace GeoSim.Domain.Sensors
{
    /// <summary>Stores an immutable estimated position and measured values from a virtual radar.</summary>
    public sealed class RadarObservation : ISensorObservation
    {
        /// <summary>Initializes one validated observation.</summary>
        public RadarObservation(
            ObservationId id,
            double observedAtSeconds,
            double processedAtSeconds,
            GeoCoordinate estimatedPosition,
            double measuredRangeMeters,
            double measuredBearingDegrees,
            double measuredElevationDegrees,
            ObservationQuality quality,
            double confidence,
            ObservationContactCategory contactCategory)
        {
            if (!id.SensorId.IsValid)
            {
                throw new ArgumentException("A valid observation identifier is required.", nameof(id));
            }

            EnsureFinite(observedAtSeconds, nameof(observedAtSeconds));
            EnsureFinite(processedAtSeconds, nameof(processedAtSeconds));
            EnsureFinite(measuredRangeMeters, nameof(measuredRangeMeters));
            EnsureFinite(measuredBearingDegrees, nameof(measuredBearingDegrees));
            EnsureFinite(measuredElevationDegrees, nameof(measuredElevationDegrees));
            EnsureFinite(confidence, nameof(confidence));
            if (observedAtSeconds < 0.0 || processedAtSeconds < observedAtSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(processedAtSeconds));
            }

            if (measuredRangeMeters <= 0.0
                || measuredBearingDegrees < 0.0
                || measuredBearingDegrees >= 360.0
                || measuredElevationDegrees < -90.0
                || measuredElevationDegrees > 90.0
                || confidence < 0.0
                || confidence > 1.0
                || !Enum.IsDefined(typeof(ObservationQuality), quality)
                || !Enum.IsDefined(typeof(ObservationContactCategory), contactCategory))
            {
                throw new ArgumentOutOfRangeException(nameof(measuredRangeMeters), "Observation measurements or metadata are outside their valid ranges.");
            }

            Id = id;
            ObservedAtSeconds = observedAtSeconds;
            ProcessedAtSeconds = processedAtSeconds;
            EstimatedPosition = estimatedPosition ?? throw new ArgumentNullException(nameof(estimatedPosition));
            MeasuredRangeMeters = measuredRangeMeters;
            MeasuredBearingDegrees = measuredBearingDegrees;
            MeasuredElevationDegrees = measuredElevationDegrees;
            Quality = quality;
            Confidence = confidence;
            ContactCategory = contactCategory;
        }

        /// <inheritdoc />
        public ObservationId Id { get; }
        /// <inheritdoc />
        public SensorId SensorId { get { return Id.SensorId; } }
        /// <inheritdoc />
        public long ObservationTickIndex { get { return Id.ObservationTickIndex; } }
        /// <inheritdoc />
        public double ObservedAtSeconds { get; }
        /// <inheritdoc />
        public double ProcessedAtSeconds { get; }
        /// <inheritdoc />
        public GeoCoordinate EstimatedPosition { get; }
        /// <inheritdoc />
        public double MeasuredRangeMeters { get; }
        /// <inheritdoc />
        public double MeasuredBearingDegrees { get; }
        /// <inheritdoc />
        public double MeasuredElevationDegrees { get; }
        /// <inheritdoc />
        public ObservationQuality Quality { get; }
        /// <inheritdoc />
        public double Confidence { get; }
        /// <inheritdoc />
        public ObservationContactCategory ContactCategory { get; }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName, "The value must be finite.");
            }
        }
    }
}
