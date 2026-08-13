using GeoSim.Core;
using GeoSim.Domain.Scenario;

namespace GeoSim.Environment.Launcher
{
    /// <summary>Provides an immutable Launcher status and inventory view.</summary>
    public sealed class LauncherSummary
    {
        internal LauncherSummary(
            EntityId launcherId,
            MovementProfileId profileId,
            LauncherStatus status,
            int total,
            int reserved,
            int available,
            int consumed)
        {
            LauncherId = launcherId;
            ProfileId = profileId;
            Status = status;
            Total = total;
            Reserved = reserved;
            Available = available;
            Consumed = consumed;
        }

        /// <summary>Gets the Launcher Facility identifier.</summary>
        public EntityId LauncherId { get; }
        /// <summary>Gets the presentation profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
        /// <summary>Gets the current Launcher status.</summary>
        public LauncherStatus Status { get; }
        /// <summary>Gets the total unconsumed inventory.</summary>
        public int Total { get; }
        /// <summary>Gets the reserved inventory count.</summary>
        public int Reserved { get; }
        /// <summary>Gets the available inventory count.</summary>
        public int Available { get; }
        /// <summary>Gets the consumed inventory count.</summary>
        public int Consumed { get; }
    }
}
