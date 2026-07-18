using System;
using GeoSim.Core;

namespace GeoSim.Environment.Communication
{
    /// <summary>Provides immutable event metadata for one communication network outcome.</summary>
    public abstract class CommunicationSimulationEvent : ISimulationEvent
    {
        protected CommunicationSimulationEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId? publisherId,
            CommunicationMessageId messageId)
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

            if (!messageId.IsValid)
            {
                throw new ArgumentException("A valid message identifier is required.", nameof(messageId));
            }

            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            PublisherId = publisherId;
            MessageId = messageId;
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get; }
        /// <summary>Gets the affected message identifier.</summary>
        public CommunicationMessageId MessageId { get; }
    }

    /// <summary>Records a message accepted for in-simulation transmission.</summary>
    public sealed class TrackReportSentEvent : CommunicationSimulationEvent
    {
        /// <summary>Initializes a Track report transmission event.</summary>
        public TrackReportSentEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId publisherId,
            CommunicationMessageId messageId,
            EntityId destinationFacilityId)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId, messageId)
        {
            DestinationFacilityId = destinationFacilityId;
        }

        /// <summary>Gets the destination Facility identifier.</summary>
        public EntityId DestinationFacilityId { get; }
    }

    /// <summary>Records one successfully delivered estimate report.</summary>
    public sealed class TrackReportReceivedEvent : CommunicationSimulationEvent
    {
        /// <summary>Initializes a Track report receipt event.</summary>
        public TrackReportReceivedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId publisherId,
            CommunicationMessageId messageId,
            EntityId sourceFacilityId)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId, messageId)
        {
            SourceFacilityId = sourceFacilityId;
        }

        /// <summary>Gets the source Facility identifier.</summary>
        public EntityId SourceFacilityId { get; }
    }

    /// <summary>Describes why one queued communication message was discarded.</summary>
    public enum CommunicationDropReason
    {
        ProbabilisticLoss,
        Expired,
        QueueAgeExceeded,
        DestinationUnavailable
    }

    /// <summary>Records a dropped message without exposing its estimate payload.</summary>
    public sealed class CommunicationMessageDroppedEvent : CommunicationSimulationEvent
    {
        /// <summary>Initializes a communication drop event.</summary>
        public CommunicationMessageDroppedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId publisherId,
            CommunicationMessageId messageId,
            CommunicationDropReason reason)
            : base(eventId, tickIndex, occurredAtSeconds, publisherId, messageId)
        {
            Reason = reason;
        }

        /// <summary>Gets the deterministic drop reason.</summary>
        public CommunicationDropReason Reason { get; }
    }

    /// <summary>Records an applied runtime link-state change.</summary>
    public sealed class CommunicationLinkStateChangedEvent : ISimulationEvent
    {
        /// <summary>Initializes an applied directed link-state change event.</summary>
        public CommunicationLinkStateChangedEvent(
            SimulationEventId eventId,
            long tickIndex,
            double occurredAtSeconds,
            EntityId sourceFacilityId,
            EntityId destinationFacilityId,
            CommunicationLinkState previousState,
            CommunicationLinkState currentState)
        {
            if (!eventId.IsValid || tickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(eventId));
            }

            if (!sourceFacilityId.IsValid || !destinationFacilityId.IsValid || sourceFacilityId == destinationFacilityId)
            {
                throw new ArgumentException("A link state event requires distinct valid Facility identifiers.");
            }

            if (double.IsNaN(occurredAtSeconds) || double.IsInfinity(occurredAtSeconds) || occurredAtSeconds < 0.0)
            {
                throw new ArgumentOutOfRangeException(nameof(occurredAtSeconds));
            }

            if (!Enum.IsDefined(typeof(CommunicationLinkState), previousState)
                || !Enum.IsDefined(typeof(CommunicationLinkState), currentState))
            {
                throw new ArgumentOutOfRangeException(nameof(currentState));
            }

            EventId = eventId;
            TickIndex = tickIndex;
            OccurredAtSeconds = occurredAtSeconds;
            SourceFacilityId = sourceFacilityId;
            DestinationFacilityId = destinationFacilityId;
            PreviousState = previousState;
            CurrentState = currentState;
        }

        /// <inheritdoc />
        public SimulationEventId EventId { get; }
        /// <inheritdoc />
        public long TickIndex { get; }
        /// <inheritdoc />
        public double OccurredAtSeconds { get; }
        /// <inheritdoc />
        public EntityId? PublisherId { get { return SourceFacilityId; } }
        /// <summary>Gets the directed link source.</summary>
        public EntityId SourceFacilityId { get; }
        /// <summary>Gets the directed link destination.</summary>
        public EntityId DestinationFacilityId { get; }
        /// <summary>Gets the condition before the change.</summary>
        public CommunicationLinkState PreviousState { get; }
        /// <summary>Gets the applied condition.</summary>
        public CommunicationLinkState CurrentState { get; }
    }
}
