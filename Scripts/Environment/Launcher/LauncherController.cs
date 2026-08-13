using System;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Scenario;

namespace GeoSim.Environment.Launcher
{
    /// <summary>Owns one bound Launcher Facility, presentation profile, and game inventory.</summary>
    public sealed class LauncherController : IDisposable
    {
        private readonly ILauncherFacilityPoseProvider _poseProvider;
        private bool _disposed;

        /// <summary>Initializes a Launcher using its own-Facility pose provider.</summary>
        public LauncherController(
            EntityId launcherId,
            MovementProfileId profileId,
            LaunchInventory inventory,
            ILauncherFacilityPoseProvider poseProvider)
        {
            if (!launcherId.IsValid)
            {
                throw new ArgumentException("A valid Launcher identifier is required.", nameof(launcherId));
            }

            if (!profileId.IsValid)
            {
                throw new ArgumentException("A valid preauthored profile identifier is required.", nameof(profileId));
            }

            LauncherId = launcherId;
            ProfileId = profileId;
            Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _poseProvider = poseProvider ?? throw new ArgumentNullException(nameof(poseProvider));
            Status = LauncherStatus.Unavailable;
            RefreshStatus();
        }

        /// <summary>Gets the bound Launcher Facility identity.</summary>
        public EntityId LauncherId { get; }
        /// <summary>Gets the configured presentation-only profile.</summary>
        public MovementProfileId ProfileId { get; }
        /// <summary>Gets the fictional game inventory.</summary>
        public LaunchInventory Inventory { get; }
        /// <summary>Gets the current Launcher state.</summary>
        public LauncherStatus Status { get; private set; }

        /// <summary>Updates availability from this Launcher’s own Facility binding.</summary>
        public LauncherStatus RefreshStatus()
        {
            EnsureNotDisposed();
            LauncherFacilityPose pose;
            if (!_poseProvider.TryGetPose(out pose) || pose == null || pose.FacilityId != LauncherId)
            {
                Status = LauncherStatus.Unavailable;
            }
            else
            {
                Status = pose.IsOperational ? LauncherStatus.Ready : LauncherStatus.Disabled;
            }

            return Status;
        }

        /// <summary>Gets the authorized own-Facility pose for presentation creation.</summary>
        public bool TryGetLaunchPose(out LauncherFacilityPose pose)
        {
            EnsureNotDisposed();
            if (RefreshStatus() != LauncherStatus.Ready)
            {
                pose = null;
                return false;
            }

            return _poseProvider.TryGetPose(out pose)
                && pose != null
                && pose.FacilityId == LauncherId
                && pose.IsOperational;
        }

        /// <summary>Creates a read-only summary for the command view.</summary>
        public LauncherSummary GetSummary()
        {
            EnsureNotDisposed();
            LauncherStatus current = RefreshStatus();
            return new LauncherSummary(
                LauncherId,
                ProfileId,
                current,
                Inventory.Total,
                Inventory.Reserved,
                Inventory.Available,
                Inventory.Consumed);
        }

        /// <summary>Releases the Launcher binding.</summary>
        public void Dispose()
        {
            _disposed = true;
            Status = LauncherStatus.Disposed;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(LauncherController));
            }
        }
    }

    /// <summary>Defines the runtime status of one bound game Launcher.</summary>
    public enum LauncherStatus
    {
        Ready,
        Disabled,
        Unavailable,
        Disposed
    }
}
