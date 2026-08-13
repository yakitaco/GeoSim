using System.Collections.Generic;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;

namespace GeoSim.Environment.Command
{
    /// <summary>Contains immutable Track, Order, Launcher, and recent outcome views.</summary>
    public sealed class CommandCenterSnapshot
    {
        internal CommandCenterSnapshot(
            IReadOnlyList<TrackCommandSnapshot> tracks,
            IReadOnlyList<EngagementOrderView> orders,
            IReadOnlyList<LauncherSummary> launchers,
            IReadOnlyList<EngagementResult> results)
        {
            Tracks = new List<TrackCommandSnapshot>(tracks).AsReadOnly();
            Orders = new List<EngagementOrderView>(orders).AsReadOnly();
            Launchers = new List<LauncherSummary>(launchers).AsReadOnly();
            Results = new List<EngagementResult>(results).AsReadOnly();
        }

        /// <summary>Gets estimate views sorted by Track identifier.</summary>
        public IReadOnlyList<TrackCommandSnapshot> Tracks { get; }
        /// <summary>Gets Order views sorted by Order identifier.</summary>
        public IReadOnlyList<EngagementOrderView> Orders { get; }
        /// <summary>Gets Launcher summaries sorted by Launcher identifier.</summary>
        public IReadOnlyList<LauncherSummary> Launchers { get; }
        /// <summary>Gets recent immutable game results in resolution order.</summary>
        public IReadOnlyList<EngagementResult> Results { get; }
    }
}
