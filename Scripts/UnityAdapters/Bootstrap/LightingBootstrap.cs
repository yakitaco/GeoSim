using GeoSim.Core;
using UnityEngine;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Reuses a unique active directional light or creates a minimal bootstrap light.
    /// </summary>
    internal static class LightingBootstrap
    {
        private static readonly Vector3 DefaultLightRotationEulerDegrees = new Vector3(50f, -30f, 0f);

        public static Light EnsureDirectionalLight(bool createIfMissing, SimulationLogger logger, Transform ownedParent)
        {
            Light[] lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
            Light directionalLight = null;
            int directionalCount = 0;
            foreach (Light light in lights)
            {
                if (light.type == LightType.Directional)
                {
                    directionalLight = light;
                    directionalCount++;
                }
            }

            if (directionalCount == 1)
            {
                return directionalLight;
            }

            if (directionalCount > 1)
            {
                logger.Log(
                    SimulationLogLevel.Warning,
                    SimulationLogCategory.VisualizationError,
                    nameof(LightingBootstrap),
                    "visual.light.ambiguous",
                    "Multiple active directional lights were found; none was modified or destroyed.");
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
                    nameof(LightingBootstrap),
                    "visual.light.missing",
                    "No active directional light was found and light creation is disabled.");
                return null;
            }

            var lightObject = new GameObject("GeoSim Directional Light");
            lightObject.transform.SetParent(ownedParent, false);
            Light createdLight = lightObject.AddComponent<Light>();
            createdLight.type = LightType.Directional;
            lightObject.transform.rotation = Quaternion.Euler(DefaultLightRotationEulerDegrees);
            return createdLight;
        }
    }
}
