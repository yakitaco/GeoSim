using System.Collections.Generic;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Environment.Communication;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    internal sealed class TrackRecord
    {
        public TrackRecord(
            TrackId id,
            EntityId ownerFacilityId,
            long createdAtTickIndex,
            double createdAtSeconds,
            ObservationEnvelope firstEnvelope,
            double measurementUncertaintyFloorMeters)
        {
            Id = id;
            OwnerFacilityId = ownerFacilityId;
            CreatedAtTickIndex = createdAtTickIndex;
            CreatedAtSeconds = createdAtSeconds;
            LastUpdatedTickIndex = createdAtTickIndex;
            LastUpdatedAtSeconds = createdAtSeconds;
            LastObservedTickIndex = firstEnvelope.Observation.ObservationTickIndex;
            LastObservedAtSeconds = firstEnvelope.Observation.ObservedAtSeconds;
            LastReceivedTickIndex = createdAtTickIndex;
            LastReceivedAtSeconds = createdAtSeconds;
            EstimatedCoordinate = firstEnvelope.Observation.EstimatedPosition;
            PositionUncertaintyMeters = System.Math.Max(
                measurementUncertaintyFloorMeters,
                firstEnvelope.PositionUncertaintyMeters);
            Confidence = firstEnvelope.Observation.Confidence;
            DetectionClass = firstEnvelope.DetectedClass;
            Status = TrackStatus.Tentative;
            MotionStateEstimate = MotionStateEstimate.Unknown;
            LastObservationEstimate = firstEnvelope.Observation.EstimatedPosition;
            LastObservationId = firstEnvelope.Observation.Id;
            ObservationReferences = new List<ObservationReference>();
            SourceFacilityIds = new SortedSet<EntityId>();
            SourceSensorIds = new SortedSet<SensorId>();
            SourceFacilityIds.Add(firstEnvelope.ReportingFacilityId);
            SourceSensorIds.Add(firstEnvelope.Observation.SensorId);
        }

        public TrackRecord(
            TrackId id,
            EntityId ownerFacilityId,
            TrackSnapshot report,
            CommunicationDelivery delivery)
        {
            Id = id;
            OwnerFacilityId = ownerFacilityId;
            Version = 1;
            Status = report.Status;
            CreatedAtSeconds = delivery.ReceivedAtSeconds;
            LastUpdatedAtSeconds = delivery.ReceivedAtSeconds;
            LastObservedAtSeconds = report.LastObservedAtSeconds;
            LastReceivedAtSeconds = delivery.ReceivedAtSeconds;
            CreatedAtTickIndex = delivery.ReceivedAtTickIndex;
            LastUpdatedTickIndex = delivery.ReceivedAtTickIndex;
            LastObservedTickIndex = report.LastObservedTickIndex;
            LastReceivedTickIndex = delivery.ReceivedAtTickIndex;
            EstimatedCoordinate = report.EstimatedCoordinate;
            PositionUncertaintyMeters = report.PositionUncertaintyMeters;
            Confidence = report.Confidence;
            DetectionClass = report.DetectionClass;
            MotionStateEstimate = report.MotionStateEstimate;
            AssociationAmbiguous = report.AssociationAmbiguous;
            FusionConflict = report.FusionConflict;
            ClosedAtTickIndex = report.Status == TrackStatus.Closed ? delivery.ReceivedAtTickIndex : -1L;
            LastObservationEstimate = report.EstimatedCoordinate;
            ObservationReferences = new List<ObservationReference>();
            SourceFacilityIds = new SortedSet<EntityId>(report.SourceFacilityIds);
            SourceFacilityIds.Add(report.OwnerFacilityId);
            SourceSensorIds = new SortedSet<SensorId>(report.SourceSensorIds);
        }

        public TrackId Id { get; }
        public long Version { get; set; } = 1;
        public TrackStatus Status { get; set; }
        public double CreatedAtSeconds { get; }
        public double LastUpdatedAtSeconds { get; set; }
        public double LastObservedAtSeconds { get; set; }
        public double LastReceivedAtSeconds { get; set; }
        public long CreatedAtTickIndex { get; }
        public long LastUpdatedTickIndex { get; set; }
        public long LastObservedTickIndex { get; set; }
        public long LastReceivedTickIndex { get; set; }
        public EntityId OwnerFacilityId { get; }
        public GeoCoordinate EstimatedCoordinate { get; set; }
        public double PositionUncertaintyMeters { get; set; }
        public double Confidence { get; set; }
        public DetectionClass DetectionClass { get; }
        public MotionStateEstimate MotionStateEstimate { get; set; }
        public bool AssociationAmbiguous { get; set; }
        public bool FusionConflict { get; set; }
        public long ClosedAtTickIndex { get; set; } = -1L;
        public GeoCoordinate LastObservationEstimate { get; set; }
        public ObservationId LastObservationId { get; set; }
        public List<ObservationReference> ObservationReferences { get; }
        public List<ActivationObservation> ActivationObservations { get; } = new List<ActivationObservation>();
        public SortedSet<EntityId> SourceFacilityIds { get; }
        public SortedSet<SensorId> SourceSensorIds { get; }

        public TrackSnapshot CreateSnapshot()
        {
            return new TrackSnapshot(
                Id,
                Version,
                Status,
                CreatedAtSeconds,
                LastUpdatedAtSeconds,
                LastObservedAtSeconds,
                LastReceivedAtSeconds,
                CreatedAtTickIndex,
                LastUpdatedTickIndex,
                LastObservedTickIndex,
                LastReceivedTickIndex,
                OwnerFacilityId,
                EstimatedCoordinate,
                PositionUncertaintyMeters,
                Confidence,
                DetectionClass,
                MotionStateEstimate,
                AssociationAmbiguous,
                FusionConflict,
                ObservationReferences,
                SourceFacilityIds,
                SourceSensorIds);
        }
    }

    internal readonly struct ActivationObservation
    {
        public ActivationObservation(ObservationId observationId, long tickIndex)
        {
            ObservationId = observationId;
            TickIndex = tickIndex;
        }

        public ObservationId ObservationId { get; }
        public long TickIndex { get; }
    }
}
