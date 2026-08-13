using System;
using GeoSim.Core;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Describes a target-estimate-based game Order request without target coordinates.</summary>
    public sealed class OrderRequest
    {
        /// <summary>Initializes a request that the Command Center will timestamp when it is submitted.</summary>
        public OrderRequest(
            OrderRequestId requestId,
            OrderIssuerKind issuerKind,
            EntityId issuerFacilityId,
            TrackId targetTrackId,
            EntityId launcherId,
            long? expectedTrackVersion = null,
            string scenarioReasonCode = null)
            : this(requestId, issuerKind, issuerFacilityId, targetTrackId, launcherId, expectedTrackVersion, scenarioReasonCode, 0, 0.0)
        {
        }

        internal OrderRequest(
            OrderRequestId requestId,
            OrderIssuerKind issuerKind,
            EntityId issuerFacilityId,
            TrackId targetTrackId,
            EntityId launcherId,
            long? expectedTrackVersion,
            string scenarioReasonCode,
            long requestTickIndex,
            double requestTimeSeconds)
        {
            if (!requestId.IsValid)
            {
                throw new ArgumentException("A valid request identifier is required.", nameof(requestId));
            }

            if (!Enum.IsDefined(typeof(OrderIssuerKind), issuerKind))
            {
                throw new ArgumentOutOfRangeException(nameof(issuerKind));
            }

            if (!targetTrackId.IsValid)
            {
                throw new ArgumentException("A valid Track identifier is required.", nameof(targetTrackId));
            }

            if (!launcherId.IsValid)
            {
                throw new ArgumentException("A valid Launcher identifier is required.", nameof(launcherId));
            }

            if (requestTickIndex < 0 || !IsFiniteNonNegative(requestTimeSeconds))
            {
                throw new ArgumentOutOfRangeException(nameof(requestTickIndex));
            }

            if (expectedTrackVersion.HasValue && expectedTrackVersion.Value < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(expectedTrackVersion));
            }

            if (issuerKind == OrderIssuerKind.Player && !issuerFacilityId.IsValid)
            {
                throw new ArgumentException("Player requests require a valid issuing Facility.", nameof(issuerFacilityId));
            }

            RequestId = requestId;
            IssuerKind = issuerKind;
            IssuerFacilityId = issuerFacilityId;
            TargetTrackId = targetTrackId;
            LauncherId = launcherId;
            ExpectedTrackVersion = expectedTrackVersion;
            ScenarioReasonCode = scenarioReasonCode;
            RequestTickIndex = requestTickIndex;
            RequestTimeSeconds = requestTimeSeconds;
        }

        /// <summary>Gets the caller idempotency identifier.</summary>
        public OrderRequestId RequestId { get; }
        /// <summary>Gets the request issuer category.</summary>
        public OrderIssuerKind IssuerKind { get; }
        /// <summary>Gets the issuing Facility identifier when available.</summary>
        public EntityId IssuerFacilityId { get; }
        /// <summary>Gets the estimated Track identifier.</summary>
        public TrackId TargetTrackId { get; }
        /// <summary>Gets the explicitly selected Launcher identifier.</summary>
        public EntityId LauncherId { get; }
        /// <summary>Gets the optional expected Track version.</summary>
        public long? ExpectedTrackVersion { get; }
        /// <summary>Gets the optional Scenario reason code.</summary>
        public string ScenarioReasonCode { get; }
        /// <summary>Gets the simulation tick at submission.</summary>
        public long RequestTickIndex { get; }
        /// <summary>Gets the simulation time in seconds at submission.</summary>
        public double RequestTimeSeconds { get; }

        internal OrderRequest WithSubmissionTime(long tickIndex, double timeSeconds)
        {
            return new OrderRequest(
                RequestId,
                IssuerKind,
                IssuerFacilityId,
                TargetTrackId,
                LauncherId,
                ExpectedTrackVersion,
                ScenarioReasonCode,
                tickIndex,
                timeSeconds);
        }

        private static bool IsFiniteNonNegative(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value) && value >= 0.0;
        }
    }

    /// <summary>Defines the fixed priority of game Order request sources.</summary>
    public enum OrderIssuerKind
    {
        Player,
        Scenario,
        GameRule
    }

    /// <summary>Describes the immediate result of submitting a game Order request.</summary>
    public enum OrderSubmissionStatus
    {
        AcceptedPending,
        DuplicateRequest,
        QueueFull,
        InvalidRequest,
        Disposed
    }
}
