using GeoSim.Core;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Provides an immutable read-only view of one Engagement Order.</summary>
    public sealed class EngagementOrderView
    {
        internal EngagementOrderView(EngagementOrder order)
        {
            OrderId = order.OrderId;
            RequestId = order.RequestId;
            IssuerKind = order.IssuerKind;
            IssuerFacilityId = order.IssuerFacilityId;
            TrackId = order.TrackId;
            TrackVersionAtIssue = order.TrackVersionAtIssue;
            TrackStateAtIssue = order.TrackStateAtIssue;
            TrackConfidenceAtIssue = order.TrackConfidenceAtIssue;
            LauncherId = order.LauncherId;
            State = order.State;
            IssuedAtTick = order.IssuedAtTick;
            IssuedAtSeconds = order.IssuedAtSeconds;
            UpdatedAtTick = order.UpdatedAtTick;
            ExpiresAtTick = order.ExpiresAtTick;
            ReasonCode = order.ReasonCode;
            Result = order.Result;
        }

        /// <summary>Gets the Order identifier.</summary>
        public EngagementOrderId OrderId { get; }
        /// <summary>Gets the originating request identifier.</summary>
        public OrderRequestId RequestId { get; }
        /// <summary>Gets the request issuer.</summary>
        public OrderIssuerKind IssuerKind { get; }
        /// <summary>Gets the issuing Facility identifier.</summary>
        public EntityId IssuerFacilityId { get; }
        /// <summary>Gets the estimated Track identifier.</summary>
        public TrackId TrackId { get; }
        /// <summary>Gets the Track version captured at issue.</summary>
        public long TrackVersionAtIssue { get; }
        /// <summary>Gets the Track state captured at issue.</summary>
        public TrackStatus TrackStateAtIssue { get; }
        /// <summary>Gets the generic Track confidence captured at issue.</summary>
        public double TrackConfidenceAtIssue { get; }
        /// <summary>Gets the selected Launcher identifier.</summary>
        public EntityId LauncherId { get; }
        /// <summary>Gets the current controlled state.</summary>
        public EngagementOrderState State { get; }
        /// <summary>Gets the issue tick.</summary>
        public long IssuedAtTick { get; }
        /// <summary>Gets the issue simulation time in seconds.</summary>
        public double IssuedAtSeconds { get; }
        /// <summary>Gets the latest transition tick.</summary>
        public long UpdatedAtTick { get; }
        /// <summary>Gets the expiry tick before launch.</summary>
        public long ExpiresAtTick { get; }
        /// <summary>Gets the latest stable reason code.</summary>
        public string ReasonCode { get; }
        /// <summary>Gets the immutable result when available.</summary>
        public EngagementResult Result { get; }
    }
}
