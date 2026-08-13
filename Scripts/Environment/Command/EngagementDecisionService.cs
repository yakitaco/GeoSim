using System;
using GeoSim.Configuration;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Applies pure game Order acceptance rules to estimate and Launcher summaries.</summary>
    public sealed class EngagementDecisionService
    {
        private readonly CommandConfig _config;

        /// <summary>Initializes decision rules from validated configuration.</summary>
        public EngagementDecisionService(CommandConfig config)
        {
            _config = (config ?? throw new ArgumentNullException(nameof(config))).Copy();
        }

        /// <summary>Evaluates an estimate and explicitly selected Launcher without geometry.</summary>
        public EngagementDecisionStatus Evaluate(
            TrackAssessmentSnapshot track,
            long? expectedTrackVersion,
            long currentTrackVersion,
            LauncherSummary launcher)
        {
            if (track == null)
            {
                return EngagementDecisionStatus.InvalidTrack;
            }

            if (track.Status == TrackStatus.Closed)
            {
                return EngagementDecisionStatus.InvalidTrack;
            }

            if (expectedTrackVersion.HasValue
                && expectedTrackVersion.Value != currentTrackVersion)
            {
                return EngagementDecisionStatus.TrackChanged;
            }

            if (currentTrackVersion < 1)
            {
                return EngagementDecisionStatus.InvalidTrack;
            }

            if (track.IsStale && !_config.AllowStaleTrackOrder)
            {
                return EngagementDecisionStatus.StaleTrack;
            }

            if (track.Confidence < _config.MinimumTrackConfidence)
            {
                return EngagementDecisionStatus.InvalidTrack;
            }

            if (launcher == null
                || launcher.Status != LauncherStatus.Ready)
            {
                return EngagementDecisionStatus.LauncherUnavailable;
            }

            if (!launcher.ProfileId.IsValid)
            {
                return EngagementDecisionStatus.InvalidProfile;
            }

            if (launcher.Available < 1)
            {
                return EngagementDecisionStatus.InventoryUnavailable;
            }

            return EngagementDecisionStatus.Accepted;
        }
    }
}
