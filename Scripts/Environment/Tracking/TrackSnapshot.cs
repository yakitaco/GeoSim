using System;
using System.Collections.Generic;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Stores an immutable estimated Track state without target truth data.</summary>
    public sealed class TrackSnapshot
    {
        /// <summary>Initializes a validated immutable estimate snapshot.</summary>
        public TrackSnapshot(
            TrackId trackId,
            long version,
            TrackStatus status,
            double createdAtSeconds,
            double lastUpdatedAtSeconds,
            double lastObservedAtSeconds,
            double lastReceivedAtSeconds,
            long createdAtTickIndex,
            long lastUpdatedTickIndex,
            long lastObservedTickIndex,
            long lastReceivedTickIndex,
            EntityId ownerFacilityId,
            GeoCoordinate estimatedCoordinate,
            double positionUncertaintyMeters,
            double confidence,
            DetectionClass detectionClass,
            MotionStateEstimate motionStateEstimate,
            bool associationAmbiguous,
            bool fusionConflict,
            IEnumerable<ObservationReference> observationReferences,
            IEnumerable<EntityId> sourceFacilityIds,
            IEnumerable<SensorId> sourceSensorIds)
        {
            if (!trackId.IsValid)
            {
                throw new ArgumentException("A valid Track identifier is required.", nameof(trackId));
            }

            if (!ownerFacilityId.IsValid)
            {
                throw new ArgumentException("A valid owner Facility identifier is required.", nameof(ownerFacilityId));
            }

            if (estimatedCoordinate == null)
            {
                throw new ArgumentNullException(nameof(estimatedCoordinate));
            }

            EnsureFiniteNonNegative(createdAtSeconds, nameof(createdAtSeconds));
            EnsureFiniteNonNegative(lastUpdatedAtSeconds, nameof(lastUpdatedAtSeconds));
            EnsureFiniteNonNegative(lastObservedAtSeconds, nameof(lastObservedAtSeconds));
            EnsureFiniteNonNegative(lastReceivedAtSeconds, nameof(lastReceivedAtSeconds));
            EnsureFiniteNonNegative(positionUncertaintyMeters, nameof(positionUncertaintyMeters));
            EnsureFinite(confidence, nameof(confidence));
            if (version < 1
                || lastUpdatedAtSeconds < createdAtSeconds
                || lastReceivedAtSeconds < lastObservedAtSeconds
                || createdAtTickIndex < 0
                || lastUpdatedTickIndex < createdAtTickIndex
                || lastObservedTickIndex < 0
                || lastReceivedTickIndex < lastObservedTickIndex
                || lastUpdatedTickIndex < createdAtTickIndex
                || confidence < 0.0
                || confidence > 1.0
                || !Enum.IsDefined(typeof(TrackStatus), status)
                || !Enum.IsDefined(typeof(DetectionClass), detectionClass)
                || !Enum.IsDefined(typeof(MotionStateEstimate), motionStateEstimate))
            {
                throw new ArgumentOutOfRangeException(nameof(version), "Track state fields are outside their valid range.");
            }

            TrackId = trackId;
            Version = version;
            Status = status;
            CreatedAtSeconds = createdAtSeconds;
            LastUpdatedAtSeconds = lastUpdatedAtSeconds;
            LastObservedAtSeconds = lastObservedAtSeconds;
            LastReceivedAtSeconds = lastReceivedAtSeconds;
            CreatedAtTickIndex = createdAtTickIndex;
            LastUpdatedTickIndex = lastUpdatedTickIndex;
            LastObservedTickIndex = lastObservedTickIndex;
            LastReceivedTickIndex = lastReceivedTickIndex;
            OwnerFacilityId = ownerFacilityId;
            EstimatedCoordinate = estimatedCoordinate;
            PositionUncertaintyMeters = positionUncertaintyMeters;
            Confidence = confidence;
            DetectionClass = detectionClass;
            MotionStateEstimate = motionStateEstimate;
            AssociationAmbiguous = associationAmbiguous;
            FusionConflict = fusionConflict;
            ObservationReferences = Copy(observationReferences, nameof(observationReferences));
            SourceFacilityIds = CopyIds(sourceFacilityIds, nameof(sourceFacilityIds));
            SourceSensorIds = CopySensors(sourceSensorIds, nameof(sourceSensorIds));
        }

        /// <summary>Gets the estimate identifier.</summary>
        public TrackId TrackId { get; }
        /// <summary>Gets the monotonically increasing version for this Track.</summary>
        public long Version { get; }
        /// <summary>Gets the estimate lifecycle status.</summary>
        public TrackStatus Status { get; }
        /// <summary>Gets the creation simulation time in seconds.</summary>
        public double CreatedAtSeconds { get; }
        /// <summary>Gets the last externally visible update time in seconds.</summary>
        public double LastUpdatedAtSeconds { get; }
        /// <summary>Gets the source Observation time in seconds.</summary>
        public double LastObservedAtSeconds { get; }
        /// <summary>Gets the local processing or message receipt time in seconds.</summary>
        public double LastReceivedAtSeconds { get; }
        /// <summary>Gets the creation tick.</summary>
        public long CreatedAtTickIndex { get; }
        /// <summary>Gets the latest state update tick.</summary>
        public long LastUpdatedTickIndex { get; }
        /// <summary>Gets the latest distinct Observation tick.</summary>
        public long LastObservedTickIndex { get; }
        /// <summary>Gets the latest processing or message receipt tick.</summary>
        public long LastReceivedTickIndex { get; }
        /// <summary>Gets the local owner Facility identifier.</summary>
        public EntityId OwnerFacilityId { get; }
        /// <summary>Gets the estimated WGS84 coordinate.</summary>
        public GeoCoordinate EstimatedCoordinate { get; }
        /// <summary>Gets the scalar game uncertainty radius in meters.</summary>
        public double PositionUncertaintyMeters { get; }
        /// <summary>Gets the generic confidence value in [0,1].</summary>
        public double Confidence { get; }
        /// <summary>Gets the coarse non-identifying detection class.</summary>
        public DetectionClass DetectionClass { get; }
        /// <summary>Gets qualitative state change with no vector or prediction.</summary>
        public MotionStateEstimate MotionStateEstimate { get; }
        /// <summary>Gets whether association had an equal-distance candidate.</summary>
        public bool AssociationAmbiguous { get; }
        /// <summary>Gets whether fusion retained a conflicting estimate separately.</summary>
        public bool FusionConflict { get; }
        /// <summary>Gets the bounded immutable observation references.</summary>
        public IReadOnlyList<ObservationReference> ObservationReferences { get; }
        /// <summary>Gets the sorted reporting Facility identifiers.</summary>
        public IReadOnlyList<EntityId> SourceFacilityIds { get; }
        /// <summary>Gets the sorted source Sensor identifiers.</summary>
        public IReadOnlyList<SensorId> SourceSensorIds { get; }

        private static IReadOnlyList<T> Copy<T>(IEnumerable<T> source, string parameterName)
        {
            if (source == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            var values = new List<T>(source);
            if (values.Exists(value => ReferenceEquals(value, null)))
            {
                throw new ArgumentException("Track references cannot contain null values.", parameterName);
            }

            return values.AsReadOnly();
        }

        private static IReadOnlyList<EntityId> CopyIds(IEnumerable<EntityId> source, string parameterName)
        {
            if (source == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            var values = new SortedSet<EntityId>();
            foreach (EntityId id in source)
            {
                if (!id.IsValid)
                {
                    throw new ArgumentException("Source Facility identifiers must be valid.", parameterName);
                }

                values.Add(id);
            }

            return new List<EntityId>(values).AsReadOnly();
        }

        private static IReadOnlyList<SensorId> CopySensors(
            IEnumerable<SensorId> source,
            string parameterName)
        {
            if (source == null)
            {
                throw new ArgumentNullException(parameterName);
            }

            var values = new SortedSet<SensorId>();
            foreach (SensorId id in source)
            {
                if (!id.IsValid)
                {
                    throw new ArgumentException("Source Sensor identifiers must be valid.", parameterName);
                }

                values.Add(id);
            }

            return new List<SensorId>(values).AsReadOnly();
        }

        private static void EnsureFiniteNonNegative(double value, string parameterName)
        {
            EnsureFinite(value, parameterName);
            if (value < 0.0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }

        private static void EnsureFinite(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }
}
