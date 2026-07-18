using System;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Adds configured uncertainty bounds and reporting provenance to one immutable Observation.</summary>
    public sealed class ObservationEnvelope
    {
        /// <summary>Initializes a validated estimate-only tracking input.</summary>
        public ObservationEnvelope(
            ISensorObservation observation,
            EntityId reportingFacilityId,
            double rangeUncertaintyMeters,
            double azimuthUncertaintyDegrees,
            double elevationUncertaintyDegrees,
            long sensorProcessedAtTickIndex,
            long trackingReceivedAtTickIndex,
            double trackingReceivedAtSeconds)
        {
            Observation = observation ?? throw new ArgumentNullException(nameof(observation));
            if (!reportingFacilityId.IsValid)
            {
                throw new ArgumentException("A valid reporting Facility identifier is required.", nameof(reportingFacilityId));
            }

            EnsureFiniteNonNegative(rangeUncertaintyMeters, nameof(rangeUncertaintyMeters));
            EnsureFiniteNonNegative(azimuthUncertaintyDegrees, nameof(azimuthUncertaintyDegrees));
            EnsureFiniteNonNegative(elevationUncertaintyDegrees, nameof(elevationUncertaintyDegrees));
            EnsureFiniteNonNegative(trackingReceivedAtSeconds, nameof(trackingReceivedAtSeconds));
            if (!observation.SensorId.IsValid
                || observation.Id.SensorId != observation.SensorId
                || observation.ObservationTickIndex < 0
                || sensorProcessedAtTickIndex < observation.ObservationTickIndex
                || trackingReceivedAtTickIndex < sensorProcessedAtTickIndex
                || observation.ObservedAtSeconds > observation.ProcessedAtSeconds
                || observation.ProcessedAtSeconds > trackingReceivedAtSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(sensorProcessedAtTickIndex), "Observation provenance must be ordered and valid.");
            }

            double positionBound = rangeUncertaintyMeters
                + observation.MeasuredRangeMeters * Math.Sin(GeoMath.DegreesToRadians(azimuthUncertaintyDegrees))
                + observation.MeasuredRangeMeters * Math.Sin(GeoMath.DegreesToRadians(elevationUncertaintyDegrees));
            if (double.IsNaN(positionBound) || double.IsInfinity(positionBound) || positionBound < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(rangeUncertaintyMeters), "The derived position uncertainty must be finite and non-negative.");
            }

            ReportingFacilityId = reportingFacilityId;
            RangeUncertaintyMeters = rangeUncertaintyMeters;
            AzimuthUncertaintyDegrees = azimuthUncertaintyDegrees;
            ElevationUncertaintyDegrees = elevationUncertaintyDegrees;
            PositionUncertaintyMeters = positionBound;
            SensorProcessedAtTickIndex = sensorProcessedAtTickIndex;
            TrackingReceivedAtTickIndex = trackingReceivedAtTickIndex;
            TrackingReceivedAtSeconds = trackingReceivedAtSeconds;
            DetectedClass = MapClass(observation.ContactCategory);
        }

        /// <summary>Gets the immutable sensor Observation.</summary>
        public ISensorObservation Observation { get; }

        /// <summary>Gets the reporting Facility identifier, not a target identifier.</summary>
        public EntityId ReportingFacilityId { get; }

        /// <summary>Gets the configured range error bound in meters.</summary>
        public double RangeUncertaintyMeters { get; }

        /// <summary>Gets the configured azimuth error bound in degrees.</summary>
        public double AzimuthUncertaintyDegrees { get; }

        /// <summary>Gets the configured elevation error bound in degrees.</summary>
        public double ElevationUncertaintyDegrees { get; }

        /// <summary>Gets the derived scalar game uncertainty bound in meters.</summary>
        public double PositionUncertaintyMeters { get; }

        /// <summary>Gets the sensor publication tick.</summary>
        public long SensorProcessedAtTickIndex { get; }

        /// <summary>Gets the tracking inbox receipt tick.</summary>
        public long TrackingReceivedAtTickIndex { get; }

        /// <summary>Gets the tracking inbox receipt simulation time.</summary>
        public double TrackingReceivedAtSeconds { get; }

        /// <summary>Gets the coarse class mapped from the Observation category.</summary>
        public DetectionClass DetectedClass { get; }

        /// <summary>Gets the optional contact signature, which is absent from the Observation contract.</summary>
        public string OptionalContactSignature { get { return null; } }

        private static DetectionClass MapClass(ObservationContactCategory category)
        {
            switch (category)
            {
                case ObservationContactCategory.FictionalThreat:
                    return DetectionClass.FictionalThreat;
                case ObservationContactCategory.Facility:
                    return DetectionClass.Facility;
                case ObservationContactCategory.Other:
                    return DetectionClass.Other;
                default:
                    throw new ArgumentOutOfRangeException(nameof(category));
            }
        }

        private static void EnsureFiniteNonNegative(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }
}
