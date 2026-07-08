using GeoSim.Geography;
using System.Collections.Generic;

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
                },
                Terrain = new TerrainConfig
                {
                    Enabled = true,
                    Center = new GeoCoordinate(0.0, 0.0, 0.0),
                    WidthMeters = 32000.0,
                    DepthMeters = 32000.0,
                    SamplesEast = 129,
                    SamplesNorth = 129,
                    BaseHeightOffsetMeters = 0.0,
                    Features = new List<TerrainFeatureDefinition>(),
                    GeneratedFeatureCount = 8,
                    MinimumFeatureRadiusMeters = 1000.0,
                    MaximumFeatureRadiusMeters = 12000.0,
                    MinimumFeatureAmplitudeMeters = -600.0,
                    MaximumFeatureAmplitudeMeters = 1800.0,
                    MinimumShapeExponent = 1.0,
                    MaximumShapeExponent = 2.5,
                    ColliderEnabled = true,
                    ColliderLayerName = "GeoSimTerrain",
                    ContactLayerName = "GeoSimEntityContact",
                    VisualOnlyLayerName = "GeoSimVisualOnly"
                },
                EntityDefaults = new EntityDefaultsConfig
                {
                    DefaultLifecycleState = "Active",
                    Threat = new EntityDisplayConfig { DisplayScale = 0.012 },
                    Interceptor = new EntityDisplayConfig { DisplayScale = 0.008 },
                    Facility = new FacilityDefaultsConfig
                    {
                        DisplayScale = 0.015,
                        DefaultHeadingDegrees = 0.0,
                        DefaultOperational = true
                    },
                    MaximumEntities = 4096
                },
                Scenario = new ScenarioConfig
                {
                    Enabled = false,
                    SelectedScenarioId = null,
                    MaximumScheduledEvents = 16384,
                    MaximumDurationTicks = 360000
                },
                Movement = new MovementConfig
                {
                    DefaultPlaybackSpeedScale = 1.0,
                    MinimumPlaybackSpeedScale = 0.25,
                    MaximumPlaybackSpeedScale = 4.0,
                    MaximumWaypointsPerProfile = 128,
                    MaximumProfileDurationTicks = 360000
                },
                Sensors = new SensorsConfig
                {
                    RadarInstances = new List<RadarSensorInstanceConfig>(),
                    Radar = new RadarSensorSettings
                    {
                        ScanPeriodTicks = 10,
                        RaysPerScan = 9,
                        MaxRangeMeters = 120000.0,
                        AzimuthHalfSpanDegrees = 60.0,
                        ElevationMinDegrees = -10.0,
                        ElevationMaxDegrees = 45.0,
                        QueryTriggerInteraction = SensorQueryTriggerInteraction.Ignore,
                        RangeErrorMaxMeters = 0.0,
                        BearingErrorMaxDegrees = 0.0,
                        ElevationErrorMaxDegrees = 0.0,
                        DetectionFailureProbability = 0.0,
                        ProcessingDelayTicks = 0,
                        ConfidenceBase = 1.0,
                        RangeQualityScaleMeters = 120000.0,
                        MaxPendingObservations = 4096
                    }
                }
            };
        }
    }
}
