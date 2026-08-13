using System;
using GeoSim.Environment.Command;
using GeoSim.Environment.Launcher;

namespace GeoSim.Environment.Engagement
{
    /// <summary>Contains data-only inputs for one abstract game outcome.</summary>
    public sealed class EngagementResolutionInput
    {
        public EngagementResolutionInput(
            EngagementOrder order,
            TrackAssessmentSnapshot track,
            bool launchCommitted,
            LauncherStatus statusAtLaunch,
            EngagementMissionSignal missionSignal)
        {
            Order = order ?? throw new ArgumentNullException(nameof(order));
            Track = track;
            if (!Enum.IsDefined(typeof(LauncherStatus), statusAtLaunch))
            {
                throw new ArgumentOutOfRangeException(nameof(statusAtLaunch));
            }

            if (missionSignal == null)
            {
                throw new ArgumentNullException(nameof(missionSignal));
            }

            LaunchCommitted = launchCommitted;
            StatusAtLaunch = statusAtLaunch;
            MissionSignal = missionSignal;
        }

        /// <summary>Gets the Order identity and captured command facts.</summary>
        public EngagementOrder Order { get; }
        /// <summary>Gets the minimal Track assessment, or null when no estimate is available.</summary>
        public TrackAssessmentSnapshot Track { get; }
        /// <summary>Gets whether the one game inventory unit was committed.</summary>
        public bool LaunchCommitted { get; }
        /// <summary>Gets the Launcher state captured when the unit was committed.</summary>
        public LauncherStatus StatusAtLaunch { get; }
        /// <summary>Gets the presentation lifecycle signal.</summary>
        public EngagementMissionSignal MissionSignal { get; }
    }

    /// <summary>Describes a presentation lifecycle signal without path or target data.</summary>
    public sealed class EngagementMissionSignal
    {
        public EngagementMissionSignal(EngagementMissionSignalKind kind, EngagementResultReason reason)
        {
            if (!Enum.IsDefined(typeof(EngagementMissionSignalKind), kind)
                || !Enum.IsDefined(typeof(EngagementResultReason), reason))
            {
                throw new ArgumentOutOfRangeException(nameof(kind));
            }

            Kind = kind;
            Reason = reason;
        }

        /// <summary>Gets the presentation lifecycle state.</summary>
        public EngagementMissionSignalKind Kind { get; }
        /// <summary>Gets the configured cancellation or failure reason.</summary>
        public EngagementResultReason Reason { get; }
    }

    /// <summary>Defines presentation lifecycle notifications consumed by the Resolver.</summary>
    public enum EngagementMissionSignalKind
    {
        Completed,
        Cancelled,
        TimedOut,
        Failed
    }
}
