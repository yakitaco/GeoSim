namespace GeoSim.Environment.Launcher
{
    /// <summary>Provides the own-Facility state for one already bound Launcher.</summary>
    public interface ILauncherFacilityPoseProvider
    {
        /// <summary>Attempts to retrieve the current own-Facility pose.</summary>
        bool TryGetPose(out LauncherFacilityPose pose);
    }
}
