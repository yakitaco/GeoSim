using System;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Engagement
{
    /// <summary>Contains the minimum generic Track facts needed by a game decision.</summary>
    public sealed class TrackAssessmentSnapshot
    {
        public TrackAssessmentSnapshot(TrackId trackId, long version, TrackStatus status, double confidence, bool isStale)
        {
            if (!trackId.IsValid || version < 1 || !Enum.IsDefined(typeof(TrackStatus), status)
                || double.IsNaN(confidence) || double.IsInfinity(confidence) || confidence < 0.0 || confidence > 1.0)
            {
                throw new ArgumentOutOfRangeException(nameof(version));
            }

            TrackId = trackId;
            Version = version;
            Status = status;
            Confidence = confidence;
            IsStale = isStale;
        }

        /// <summary>Gets the estimate record identifier.</summary>
        public TrackId TrackId { get; }
        /// <summary>Gets the monotonically increasing estimate version.</summary>
        public long Version { get; }
        /// <summary>Gets the estimate lifecycle state.</summary>
        public TrackStatus Status { get; }
        /// <summary>Gets generic confidence in [0,1].</summary>
        public double Confidence { get; }
        /// <summary>Gets whether the estimate is stale.</summary>
        public bool IsStale { get; }
    }
}
