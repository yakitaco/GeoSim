using System;
using GeoSim.Core;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Communication
{
    /// <summary>Describes the supported estimate-only in-simulation message kind.</summary>
    public enum CommunicationMessageType
    {
        TrackReport
    }

    /// <summary>Describes the deterministic same-tick delivery ordering priority.</summary>
    public enum CommunicationPriority
    {
        Low,
        Normal,
        High
    }

    /// <summary>Contains one immutable, versioned Track estimate report and its routing metadata.</summary>
    public sealed class CommunicationMessage
    {
        /// <summary>Gets the supported message schema version.</summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>Initializes a validated immutable estimate report header and payload.</summary>
        public CommunicationMessage(
            CommunicationMessageId messageId,
            int schemaVersion,
            CommunicationMessageType messageType,
            EntityId sourceFacilityId,
            EntityId destinationFacilityId,
            double createdAtSeconds,
            double sentAtSeconds,
            double expiryAtSeconds,
            long createdAtTickIndex,
            long sentAtTickIndex,
            long expiryTickIndex,
            CommunicationPriority priority,
            TrackSnapshot payload)
        {
            if (!messageId.IsValid)
            {
                throw new ArgumentException("A valid message identifier is required.", nameof(messageId));
            }

            if (schemaVersion != CurrentSchemaVersion)
            {
                throw new ArgumentOutOfRangeException(nameof(schemaVersion));
            }

            if (!Enum.IsDefined(typeof(CommunicationMessageType), messageType)
                || !Enum.IsDefined(typeof(CommunicationPriority), priority))
            {
                throw new ArgumentOutOfRangeException(nameof(messageType));
            }

            if (!sourceFacilityId.IsValid || !destinationFacilityId.IsValid || sourceFacilityId == destinationFacilityId)
            {
                throw new ArgumentException("Messages require distinct valid source and destination Facility identifiers.");
            }

            EnsureFiniteNonNegative(createdAtSeconds, nameof(createdAtSeconds));
            EnsureFiniteNonNegative(sentAtSeconds, nameof(sentAtSeconds));
            EnsureFiniteNonNegative(expiryAtSeconds, nameof(expiryAtSeconds));
            if (createdAtTickIndex < 0
                || sentAtTickIndex < createdAtTickIndex
                || expiryTickIndex <= sentAtTickIndex
                || sentAtSeconds < createdAtSeconds
                || expiryAtSeconds < sentAtSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(sentAtTickIndex), "Message timestamps must be ordered and finite.");
            }

            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            if (payload.CreatedAtTickIndex > createdAtTickIndex
                || payload.LastUpdatedTickIndex > sentAtTickIndex
                || payload.LastObservedTickIndex > sentAtTickIndex
                || payload.LastReceivedTickIndex > sentAtTickIndex
                || payload.CreatedAtSeconds > createdAtSeconds
                || payload.LastUpdatedAtSeconds > sentAtSeconds
                || payload.LastObservedAtSeconds > sentAtSeconds
                || payload.LastReceivedAtSeconds > sentAtSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(payload), "The estimate payload cannot contain future timestamps.");
            }

            MessageId = messageId;
            SchemaVersion = schemaVersion;
            MessageType = messageType;
            SourceFacilityId = sourceFacilityId;
            DestinationFacilityId = destinationFacilityId;
            CreatedAtSeconds = createdAtSeconds;
            SentAtSeconds = sentAtSeconds;
            ExpiryAtSeconds = expiryAtSeconds;
            CreatedAtTickIndex = createdAtTickIndex;
            SentAtTickIndex = sentAtTickIndex;
            ExpiryTickIndex = expiryTickIndex;
            Priority = priority;
            Payload = payload;
        }

        /// <summary>Gets the unique message identifier.</summary>
        public CommunicationMessageId MessageId { get; }
        /// <summary>Gets the message schema version.</summary>
        public int SchemaVersion { get; }
        /// <summary>Gets the supported message kind.</summary>
        public CommunicationMessageType MessageType { get; }
        /// <summary>Gets the sending Facility identifier.</summary>
        public EntityId SourceFacilityId { get; }
        /// <summary>Gets the receiving Facility identifier.</summary>
        public EntityId DestinationFacilityId { get; }
        /// <summary>Gets the source estimate creation time in simulation seconds.</summary>
        public double CreatedAtSeconds { get; }
        /// <summary>Gets the submission time in simulation seconds.</summary>
        public double SentAtSeconds { get; }
        /// <summary>Gets the expiry time in simulation seconds.</summary>
        public double ExpiryAtSeconds { get; }
        /// <summary>Gets the source estimate creation tick.</summary>
        public long CreatedAtTickIndex { get; }
        /// <summary>Gets the submission tick.</summary>
        public long SentAtTickIndex { get; }
        /// <summary>Gets the exclusive expiry tick.</summary>
        public long ExpiryTickIndex { get; }
        /// <summary>Gets the deterministic scheduling priority.</summary>
        public CommunicationPriority Priority { get; }
        /// <summary>Gets the immutable estimated Track payload.</summary>
        public TrackSnapshot Payload { get; }

        private static void EnsureFiniteNonNegative(double value, string parameterName)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value < 0.0)
            {
                throw new ArgumentOutOfRangeException(parameterName);
            }
        }
    }

    /// <summary>Records successful delivery separately from immutable message header times.</summary>
    public sealed class CommunicationDelivery
    {
        /// <summary>Initializes a successful receipt record for a message.</summary>
        public CommunicationDelivery(CommunicationMessage message, long receivedAtTickIndex, double receivedAtSeconds)
        {
            Message = message ?? throw new ArgumentNullException(nameof(message));
            if (receivedAtTickIndex < message.SentAtTickIndex
                || double.IsNaN(receivedAtSeconds)
                || double.IsInfinity(receivedAtSeconds)
                || receivedAtSeconds < message.SentAtSeconds)
            {
                throw new ArgumentOutOfRangeException(nameof(receivedAtTickIndex));
            }

            ReceivedAtTickIndex = receivedAtTickIndex;
            ReceivedAtSeconds = receivedAtSeconds;
        }

        /// <summary>Gets the immutable message.</summary>
        public CommunicationMessage Message { get; }
        /// <summary>Gets the successful receipt tick.</summary>
        public long ReceivedAtTickIndex { get; }
        /// <summary>Gets the successful receipt time in simulation seconds.</summary>
        public double ReceivedAtSeconds { get; }
    }

    /// <summary>Describes a runtime communication link condition.</summary>
    public enum CommunicationLinkState
    {
        Connected,
        Delayed,
        Disconnected
    }

    /// <summary>Describes a message submission outcome.</summary>
    public enum CommunicationSendStatus
    {
        Accepted,
        CapacityExceeded,
        MessageTooLarge,
        InvalidMessage,
        EndpointUnavailable
    }

    /// <summary>Contains a typed message submission result.</summary>
    public readonly struct CommunicationSendResult
    {
        /// <summary>Initializes a typed message submission outcome.</summary>
        public CommunicationSendResult(CommunicationSendStatus status, CommunicationMessageId messageId)
        {
            Status = status;
            MessageId = messageId;
        }

        /// <summary>Gets the submission status.</summary>
        public CommunicationSendStatus Status { get; }
        /// <summary>Gets the submitted message identifier, if accepted.</summary>
        public CommunicationMessageId MessageId { get; }
        /// <summary>Gets whether the network accepted the message.</summary>
        public bool IsAccepted { get { return Status == CommunicationSendStatus.Accepted; } }
    }
}
