using GeoSim.Domain.Entities;

namespace GeoSim.Environment.Launcher
{
    /// <summary>Reads pose and operational state only from its bound Facility instance.</summary>
    public sealed class FacilityLauncherPoseProvider : ILauncherFacilityPoseProvider
    {
        private readonly FacilityEntity _facility;

        /// <summary>Initializes a provider bound to one Facility.</summary>
        public FacilityLauncherPoseProvider(FacilityEntity facility)
        {
            _facility = facility ?? throw new System.ArgumentNullException(nameof(facility));
        }

        /// <inheritdoc />
        public bool TryGetPose(out LauncherFacilityPose pose)
        {
            if (_facility.LifecycleState == EntityLifecycleState.Removed)
            {
                pose = null;
                return false;
            }

            pose = new LauncherFacilityPose(
                _facility.Id,
                _facility.Position,
                _facility.IsOperational && _facility.LifecycleState == EntityLifecycleState.Active);
            return true;
        }
    }
}
