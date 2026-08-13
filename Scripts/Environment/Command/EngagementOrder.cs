using System;
using GeoSim.Core;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Stores one immutable request identity and controlled game Order lifecycle state.</summary>
    public sealed class EngagementOrder
    {
        internal EngagementOrder(
            EngagementOrderId orderId,
            OrderRequest request,
            long trackVersionAtIssue,
            TrackStatus trackStateAtIssue,
            double trackConfidenceAtIssue,
            long issuedAtTick,
            double issuedAtSeconds,
            long expiresAtTick)
        {
            OrderId = orderId;
            RequestId = request.RequestId;
            IssuerKind = request.IssuerKind;
            IssuerFacilityId = request.IssuerFacilityId;
            TrackId = request.TargetTrackId;
            TrackVersionAtIssue = trackVersionAtIssue;
            TrackStateAtIssue = trackStateAtIssue;
            TrackConfidenceAtIssue = trackConfidenceAtIssue;
            LauncherId = request.LauncherId;
            IssuedAtTick = issuedAtTick;
            IssuedAtSeconds = issuedAtSeconds;
            ExpiresAtTick = expiresAtTick;
            UpdatedAtTick = issuedAtTick;
            State = EngagementOrderState.Submitted;
        }

        /// <summary>Gets the unique Order identifier.</summary>
        public EngagementOrderId OrderId { get; }
        /// <summary>Gets the original caller request identifier.</summary>
        public OrderRequestId RequestId { get; }
        /// <summary>Gets the request issuer category.</summary>
        public OrderIssuerKind IssuerKind { get; }
        /// <summary>Gets the issuing Facility identifier.</summary>
        public EntityId IssuerFacilityId { get; }
        /// <summary>Gets the estimate record identifier used by this Order.</summary>
        public TrackId TrackId { get; }
        /// <summary>Gets the Track version captured when the Order was issued.</summary>
        public long TrackVersionAtIssue { get; }
        /// <summary>Gets the Track state captured when the Order was issued.</summary>
        public TrackStatus TrackStateAtIssue { get; }
        /// <summary>Gets the generic Track confidence captured when the Order was issued.</summary>
        public double TrackConfidenceAtIssue { get; }
        /// <summary>Gets the explicitly selected Launcher.</summary>
        public EntityId LauncherId { get; }
        /// <summary>Gets the current controlled state.</summary>
        public EngagementOrderState State { get; private set; }
        /// <summary>Gets the issue tick.</summary>
        public long IssuedAtTick { get; }
        /// <summary>Gets the issue time in seconds.</summary>
        public double IssuedAtSeconds { get; }
        /// <summary>Gets the latest state transition tick.</summary>
        public long UpdatedAtTick { get; private set; }
        /// <summary>Gets the expiry tick before launch.</summary>
        public long ExpiresAtTick { get; }
        /// <summary>Gets the latest stable reason code.</summary>
        public string ReasonCode { get; private set; }
        /// <summary>Gets the attached immutable result when resolved.</summary>
        public EngagementResult Result { get; private set; }

        internal void Transition(EngagementOrderState state, long tickIndex, string reasonCode)
        {
            State = state;
            UpdatedAtTick = tickIndex;
            ReasonCode = reasonCode;
        }

        internal void SetResult(EngagementResult result)
        {
            Result = result ?? throw new ArgumentNullException(nameof(result));
        }
    }

    /// <summary>Defines the command Order lifecycle.</summary>
    public enum EngagementOrderState
    {
        Submitted,
        Accepted,
        Reserved,
        Launched,
        Resolving,
        Resolved,
        Rejected,
        Cancelled,
        Expired
    }

    /// <summary>Describes a typed Order policy decision.</summary>
    public enum EngagementDecisionStatus
    {
        Accepted,
        InvalidRequest,
        InvalidTrack,
        StaleTrack,
        TrackChanged,
        TrackUnavailable,
        LauncherUnavailable,
        InvalidProfile,
        InventoryUnavailable,
        QueueFull,
        CapacityReached,
        InvalidOrderTransition
    }
}
