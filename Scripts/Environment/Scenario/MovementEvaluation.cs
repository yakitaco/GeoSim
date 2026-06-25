using System;
using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Contains one deterministic geographic movement sample.</summary>
    public sealed class MovementEvaluation
    {
        internal MovementEvaluation(GeoCoordinate position, int segmentIndex, int reachedWaypointCount, bool isCompleted)
        {
            Position = position ?? throw new ArgumentNullException(nameof(position));
            SegmentIndex = segmentIndex;
            ReachedWaypointCount = reachedWaypointCount;
            IsCompleted = isCompleted;
        }

        /// <summary>Gets the authoritative WGS84 position for the sample.</summary>
        public GeoCoordinate Position { get; }

        /// <summary>Gets the current segment index.</summary>
        public int SegmentIndex { get; }

        /// <summary>Gets the number of waypoints reached in profile order.</summary>
        public int ReachedWaypointCount { get; }

        /// <summary>Gets whether the final waypoint has been reached.</summary>
        public bool IsCompleted { get; }
    }
}
