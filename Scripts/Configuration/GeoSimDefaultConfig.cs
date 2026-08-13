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
                SchemaVersion = ConfigMigration.CurrentSchemaVersion,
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
                },
                Tracking = new TrackingConfig
                {
                    AssociationDistanceMeters = 20000.0,
                    AssociationMaximumAgeTicks = 20,
                    ActivationObservationCount = 2,
                    ActivationWindowTicks = 30,
                    CoastAfterTicks = 10,
                    LostAfterTicks = 50,
                    ReacquireWindowTicks = 100,
                    ArchiveAfterTicks = 1000,
                    ClosedRetentionTicks = 600,
                    SmoothingAlpha = 0.5,
                    MotionChangeThresholdMeters = 100.0,
                    ConfidenceGain = 0.2,
                    ConfidenceDecayPerTick = 0.02,
                    LostConfidenceMaximum = 0.25,
                    MeasurementUncertaintyFloorMeters = 100.0,
                    UncertaintyGrowthMetersPerTick = 100.0,
                    UncertaintyMaximumMeters = 100000.0,
                    ObservationBufferCapacity = 32,
                    TotalObservationBufferCapacity = 100000,
                    ObservationInboxCapacity = 8192,
                    ObservationDedupCapacity = 100000,
                    ObservationDedupWindowTicks = 1200,
                    ObservationRetentionTicks = 600,
                    GlobalTrackCapacity = 4096
                },
                Communication = new CommunicationConfig
                {
                    DelayMode = CommunicationDelayMode.Fixed,
                    DefaultDelayTicks = 2,
                    MinimumDelayTicks = 0,
                    MaximumDelayTicks = 10,
                    LossProbability = 0.05,
                    DuplicateProbability = 0.0,
                    MessageTtlTicks = 600,
                    MaxQueuedTicks = 100,
                    QueueCapacity = 1024,
                    DeduplicationCapacity = 100000,
                    DeduplicationWindowTicks = 1200,
                    MaxMessageBytes = 65536,
                    TrackReportPeriodTicks = 10,
                    Links = new List<CommunicationLinkConfig>(),
                    StaleAfterTicks = 30
                },
                Command = new CommandConfig
                {
                    FacilityInstanceKey = null,
                    AllowStaleTrackOrder = false,
                    MinimumTrackConfidence = 0.4,
                    RequireCurrentTrackVersion = true,
                    OrderTimeoutTicks = 100,
                    RequestQueueCapacity = 1024,
                    ActiveOrderCapacity = 1024,
                    OrderHistoryCapacity = 10000,
                    ResultHistoryCapacity = 10000,
                    RequestDedupCapacity = 4096,
                    RequestDedupRetentionTicks = 36000
                },
                Launcher = new LauncherConfig
                {
                    InterceptorDefinitionId = null,
                    InitialInventory = 3,
                    MaximumInventory = 10,
                    AutoRefillEnabled = false,
                    RefillAmount = 1,
                    RefillDelayTicks = 0,
                    ProfileByInstanceKey = new List<LauncherProfileConfig>()
                },
                Mission = new MissionConfig
                {
                    TimeoutTicks = 300,
                    CancelIfTrackStalesBeforeLaunch = true
                },
                GameRule = new GameRuleConfig
                {
                    BaseSuccessProbability = 0.5,
                    ConfidenceWeight = 0.25,
                    ScenarioAdjustment = 0.0,
                    ScenarioOverrideEnabled = true
                }
            };
        }
    }
}
