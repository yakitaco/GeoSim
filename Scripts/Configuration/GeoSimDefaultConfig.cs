using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Creates the approved default configuration.
    /// </summary>
    public sealed class GeoSimDefaultConfig
    {
        /// <summary>
        /// Creates a new configuration using the approved initial values.
        /// </summary>
        /// <returns>A fresh configuration using the current schema.</returns>
        public GeoSimConfig CreateDefaults()
        {
            return new GeoSimConfig
            {
                SchemaVersion = 1,
                General = new GeneralConfig
                {
                    MasterSeed = 1UL,
                    MinimumLogLevel = "Information"
                },
                Simulation = new SimulationConfig
                {
                    FixedTickSeconds = 0.1,
                    InitialTimeScale = 1.0,
                    MinimumTimeScale = 0.25,
                    MaximumTimeScale = 4.0,
                    MaximumTicksPerFrame = 8,
                    StartPaused = false
                },
                Geography = new GeographyConfig
                {
                    ReferenceOrigin = new GeoCoordinate(0.0, 0.0, 0.0)
                },
                Rendering = new RenderingConfig
                {
                    MetersPerUnityUnit = 1000.0,
                    CreateCameraIfMissing = true,
                    CreateDirectionalLightIfMissing = true,
                    CreateBootstrapFloor = true,
                    BootstrapFloorSizeMeters = 10000.0
                }
            };
        }
    }
}
