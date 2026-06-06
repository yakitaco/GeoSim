using UnityEngine;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Ensures a bootstrap component exists after a scene has loaded.
    /// </summary>
    internal static class GeoSimRuntimeInitializer
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            GeoSimBootstrap.ResetActiveInstance();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBootstrap()
        {
            GeoSimBootstrap[] existing = Object.FindObjectsByType<GeoSimBootstrap>(FindObjectsSortMode.None);
            if (existing.Length > 0)
            {
                return;
            }

            var root = new GameObject("GeoSim Root");
            root.AddComponent<GeoSimBootstrap>();
        }
    }
}
