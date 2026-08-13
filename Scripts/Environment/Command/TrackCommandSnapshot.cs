using System;
using GeoSim.Environment.Tracking;

namespace GeoSim.Environment.Command
{
    /// <summary>Pairs an immutable estimate view with its latest event-carried version.</summary>
    public sealed class TrackCommandSnapshot
    {
        internal TrackCommandSnapshot(CommandTrackView view, long version)
        {
            View = view ?? throw new ArgumentNullException(nameof(view));
            if (version < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(version));
            }

            Version = version;
        }

        /// <summary>Gets the immutable estimate view.</summary>
        public CommandTrackView View { get; }
        /// <summary>Gets the monotonically increasing Track version.</summary>
        public long Version { get; }
    }
}
