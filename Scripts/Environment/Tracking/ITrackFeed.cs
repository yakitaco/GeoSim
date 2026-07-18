using System;
using System.Collections.Generic;
using GeoSim.Core;
using GeoSim.Domain.Sensors;
using GeoSim.Geography;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Provides immutable estimated Track views to downstream game systems.</summary>
    public interface ITrackFeed
    {
        /// <summary>Raised when a central immutable estimate is updated.</summary>
        event Action<TrackUpdatedEvent> TrackUpdated;

        /// <summary>Gets Track views sorted by Track identifier.</summary>
        IReadOnlyList<CommandTrackView> GetSnapshot();

        /// <summary>Looks up an estimate without exposing target truth.</summary>
        TrackLookupResult TryGet(TrackId trackId);
    }

    /// <summary>Stores an immutable command-side view and integer freshness values.</summary>
    public sealed class CommandTrackView
    {
        internal CommandTrackView(TrackSnapshot snapshot, long currentTickIndex, int staleAfterTicks)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            if (currentTickIndex < 0 || staleAfterTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(currentTickIndex));
            }

            TrackId = snapshot.TrackId;
            Status = snapshot.Status;
            EstimatedCoordinate = snapshot.EstimatedCoordinate;
            PositionUncertaintyMeters = snapshot.PositionUncertaintyMeters;
            Confidence = snapshot.Confidence;
            DetectionClass = snapshot.DetectionClass;
            SourceFacilityIds = snapshot.SourceFacilityIds;
            SourceSensorIds = snapshot.SourceSensorIds;
            LastObservedAtSeconds = snapshot.LastObservedAtSeconds;
            LastReceivedAtSeconds = snapshot.LastReceivedAtSeconds;
            ObservedAgeTicks = currentTickIndex - snapshot.LastObservedTickIndex;
            ReceivedAgeTicks = currentTickIndex - snapshot.LastReceivedTickIndex;
            IsStale = ObservedAgeTicks > staleAfterTicks;
        }

        /// <summary>Gets the estimate identifier.</summary>
        public TrackId TrackId { get; }
        /// <summary>Gets the estimate lifecycle status.</summary>
        public TrackStatus Status { get; }
        /// <summary>Gets the estimated WGS84 coordinate.</summary>
        public GeoCoordinate EstimatedCoordinate { get; }
        /// <summary>Gets the scalar game uncertainty radius in meters.</summary>
        public double PositionUncertaintyMeters { get; }
        /// <summary>Gets generic confidence in [0,1].</summary>
        public double Confidence { get; }
        /// <summary>Gets the coarse non-identifying contact class.</summary>
        public DetectionClass DetectionClass { get; }
        /// <summary>Gets reporting Facility provenance.</summary>
        public IReadOnlyList<EntityId> SourceFacilityIds { get; }
        /// <summary>Gets reporting Sensor provenance.</summary>
        public IReadOnlyList<SensorId> SourceSensorIds { get; }
        /// <summary>Gets the last source Observation time in simulation seconds.</summary>
        public double LastObservedAtSeconds { get; }
        /// <summary>Gets the last central receipt time in simulation seconds.</summary>
        public double LastReceivedAtSeconds { get; }
        /// <summary>Gets the number of ticks since the latest source Observation.</summary>
        public long ObservedAgeTicks { get; }
        /// <summary>Gets the number of ticks since the latest central receipt.</summary>
        public long ReceivedAgeTicks { get; }
        /// <summary>Gets whether the source estimate exceeds the configured freshness threshold.</summary>
        public bool IsStale { get; }
    }

    /// <summary>Describes the result of a read-only Track lookup.</summary>
    public enum TrackLookupStatus
    {
        NotFound,
        Closed,
        Stale,
        Available
    }

    /// <summary>Contains a typed immutable Track lookup outcome.</summary>
    public sealed class TrackLookupResult
    {
        internal TrackLookupResult(TrackLookupStatus status, CommandTrackView view)
        {
            Status = status;
            View = view;
        }

        /// <summary>Gets the lookup status.</summary>
        public TrackLookupStatus Status { get; }
        /// <summary>Gets the estimate view when found.</summary>
        public CommandTrackView View { get; }
    }
}
