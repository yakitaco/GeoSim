using System;
using GeoSim.Core;

namespace GeoSim.Environment.Tracking
{
    /// <summary>Provides immutable event data for one Track lifecycle change.</summary>
    public abstract class TrackSimulationEvent : ISimulationEvent
    {
        protected TrackSimulationEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId publisherId,
            TrackSnapshot snapshot)
        {
            if (!eventId.IsValid)
            {
                throw new ArgumentException("A valid event identifier is required.", nameof(eventId));
            }

            if (tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(tickIndex));
            }

            if (double.IsNaN(occurredAtSeconds) || double.IsInfinity(occurredAtSeconds) || occurredAtSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(occurredAtSeconds));
            }

            if (!publisherId.IsValid)
            {
                throw new ArgumentException("A valid publisher Facility identifier is required.", nameof(publisherId));
            }

            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            PublisherId = publisherId;
            Snapshot = snapshot ?? throw new ArgumentNullException(nameof(snapshot));
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get; }
        /// <summary>Gets the immutable estimate state after the change.</summary>
        public TrackSnapshot Snapshot { get; }
    }

    /// <summary>Records allocation of a new local or central estimate.</summary>
    public sealed class TrackCreatedEvent : TrackSimulationEvent
    {
        /// <summary>Initializes a Track creation event.</summary>
        public TrackCreatedEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, EntityId publisherId, TrackSnapshot snapshot)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId, snapshot)
        {
        }
    }

    /// <summary>Records an estimate, confidence, history, or provenance update.</summary>
    public sealed class TrackUpdatedEvent : TrackSimulationEvent
    {
        /// <summary>Initializes a Track update event.</summary>
        public TrackUpdatedEvent(SimulationEventId eventId, long tickIndex, double occurredAtSeconds, EntityId publisherId, TrackSnapshot snapshot)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId, snapshot)
        {
        }
    }

    /// <summary>Records one lifecycle status transition.</summary>
    public sealed class TrackStateChangedEvent : TrackSimulationEvent
    {
        /// <summary>Initializes a status transition event.</summary>
        public TrackStateChangedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId publisherId,
            TrackStatus previousStatus,
            TrackSnapshot snapshot)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId, snapshot)
        {
            PreviousStatus = previousStatus;
        }

        /// <summary>Gets the status before the transition.</summary>
        public TrackStatus PreviousStatus { get; }

        /// <summary>Gets the status after the transition.</summary>
        public TrackStatus CurrentStatus { get { return Snapshot.Status; } }
    }
}
