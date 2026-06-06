using GeoSim.Core;
using UnityEngine;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Reuses a unique active camera or creates a minimal bootstrap camera.
    /// </summary>
    internal static class CameraBootstrap
    {
        private const float DefaultCameraHeightUnits = 15f;
        private const float DefaultCameraBackOffsetUnits = 15f;

        public static Camera EnsureCamera(bool createIfMissing, SimulationLogger logger, Transform ownedParent)
        {
            Camera[] cameras = Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);
            if (cameras.Length == 1)
            {
                return cameras[0];
            }

            if (cameras.Length > 1)
            {
                logger.Log(
                    SimulationLogLevel.Warning,
                    SimulationLogCategory.VisualizationError,
                    nameof(CameraBootstrap),
                    "visual.camera.ambiguous",
                    "Multiple active cameras were found; none was modified or destroyed.");
                if (!createIfMissing)
                {
                    return null;
                }
            }
            else if (!createIfMissing)
            {
                logger.Log(
                    SimulationLogLevel.Warning,
                    SimulationLogCategory.VisualizationError,
                    nameof(CameraBootstrap),
                    "visual.camera.missing",
                    "No active camera was found and camera creation is disabled.");
                return null;
            }

            var cameraObject = new GameObject("GeoSim Camera");
            cameraObject.transform.SetParent(ownedParent, false);
            Camera camera = cameraObject.AddComponent<Camera>();
            cameraObject.transform.SetPositionAndRotation(
                new Vector3(0f, DefaultCameraHeightUnits, -DefaultCameraBackOffsetUnits),
                Quaternion.identity);
            cameraObject.transform.LookAt(Vector3.zero);
            return camera;
        }
    }
}
