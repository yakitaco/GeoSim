using System;
using System.Collections.Generic;
using GeoSim.Geography;

namespace GeoSim.Configuration
{
    /// <summary>
    /// Contains the versioned configuration used to create a simulation world.
    /// </summary>
    public sealed class GeoSimConfig
    {
        /// <summary>Gets or sets the supported configuration schema version.</summary>
        public int SchemaVersion { get; set; }

        /// <summary>Gets or sets general run settings.</summary>
        public GeneralConfig General { get; set; }

        /// <summary>Gets or sets fixed-step simulation settings.</summary>
        public SimulationConfig Simulation { get; set; }

        /// <summary>Gets or sets the technical WGS84 reference origin.</summary>
        public GeographyConfig Geography { get; set; }

        /// <summary>Gets or sets minimal bootstrap rendering settings.</summary>
        public RenderingConfig Rendering { get; set; }

        /// <summary>Gets or sets optional terrain generation settings.</summary>
        public TerrainConfig Terrain { get; set; }

        /// <summary>Gets or sets optional initial entity defaults.</summary>
        public EntityDefaultsConfig EntityDefaults { get; set; }

        /// <summary>Gets or sets optional scenario selection and validation limits.</summary>
        public ScenarioConfig Scenario { get; set; }

        /// <summary>Gets or sets optional waypoint playback settings.</summary>
        public MovementConfig Movement { get; set; }

        /// <summary>Gets or sets optional virtual sensor settings.</summary>
        public SensorsConfig Sensors { get; set; }

        /// <summary>Gets or sets bounded game-only Track processing settings.</summary>
        public TrackingConfig Tracking { get; set; }

        /// <summary>Gets or sets bounded fictional communication settings.</summary>
        public CommunicationConfig Communication { get; set; }

        /// <summary>Gets or sets bounded command request and history settings.</summary>
        public CommandConfig Command { get; set; }

        /// <summary>Gets or sets fictional launcher inventory and profile bindings.</summary>
        public LauncherConfig Launcher { get; set; }

        /// <summary>Gets or sets bounded presentation mission settings.</summary>
        public MissionConfig Mission { get; set; }

        /// <summary>Gets or sets fictional game outcome parameters.</summary>
        public GameRuleConfig GameRule { get; set; }

        /// <summary>
        /// Creates a deep copy of this configuration.
        /// </summary>
        /// <returns>A new configuration with equivalent values.</returns>
        public GeoSimConfig Copy()
        {
            return new GeoSimConfig
            {
                SchemaVersion = SchemaVersion,
                General = General == null ? null : General.Copy(),
                Simulation = Simulation == null ? null : Simulation.Copy(),
                Geography = Geography == null ? null : Geography.Copy(),
                Rendering = Rendering == null ? null : Rendering.Copy(),
                Terrain = Terrain == null ? null : Terrain.Copy(),
                EntityDefaults = EntityDefaults == null ? null : EntityDefaults.Copy(),
                Scenario = Scenario == null ? null : Scenario.Copy(),
                Movement = Movement == null ? null : Movement.Copy(),
                Sensors = Sensors == null ? null : Sensors.Copy(),
                Tracking = Tracking == null ? null : Tracking.Copy(),
                Communication = Communication == null ? null : Communication.Copy(),
                Command = Command == null ? null : Command.Copy(),
                Launcher = Launcher == null ? null : Launcher.Copy(),
                Mission = Mission == null ? null : Mission.Copy(),
                GameRule = GameRule == null ? null : GameRule.Copy()
            };
        }
    }

    /// <summary>Contains seed and logging settings.</summary>
    public sealed class GeneralConfig
    {
        /// <summary>Gets or sets the unsigned 64-bit master seed.</summary>
        public ulong MasterSeed { get; set; }

        /// <summary>Gets or sets the minimum log level name.</summary>
        public string MinimumLogLevel { get; set; }

        internal GeneralConfig Copy()
        {
            return new GeneralConfig { MasterSeed = MasterSeed, MinimumLogLevel = MinimumLogLevel };
        }
    }

    /// <summary>Contains deterministic simulation clock settings.</summary>
    public sealed class SimulationConfig
    {
        /// <summary>Gets or sets the fixed simulation tick duration in seconds.</summary>
        public double FixedTickSeconds { get; set; }

        /// <summary>Gets or sets the initial real-time scale multiplier.</summary>
        public double InitialTimeScale { get; set; }

        /// <summary>Gets or sets the allowed minimum time scale.</summary>
        public double MinimumTimeScale { get; set; }

        /// <summary>Gets or sets the allowed maximum time scale.</summary>
        public double MaximumTimeScale { get; set; }

        /// <summary>Gets or sets the maximum automatic ticks processed in one frame.</summary>
        public int MaximumTicksPerFrame { get; set; }

        /// <summary>Gets or sets whether the world begins paused.</summary>
        public bool StartPaused { get; set; }

        internal SimulationConfig Copy()
        {
            return new SimulationConfig
            {
                FixedTickSeconds = FixedTickSeconds,
                InitialTimeScale = InitialTimeScale,
                MinimumTimeScale = MinimumTimeScale,
                MaximumTimeScale = MaximumTimeScale,
                MaximumTicksPerFrame = MaximumTicksPerFrame,
                StartPaused = StartPaused
            };
        }
    }

    /// <summary>Contains the immutable technical geographic reference origin.</summary>
    public sealed class GeographyConfig
    {
        /// <summary>Gets or sets the WGS84 reference origin.</summary>
        public GeoCoordinate ReferenceOrigin { get; set; }

        internal GeographyConfig Copy()
        {
            return new GeographyConfig { ReferenceOrigin = ReferenceOrigin };
        }
    }

    /// <summary>Contains one-way rendering scale and bootstrap display settings.</summary>
    public sealed class RenderingConfig
    {
        /// <summary>Gets or sets meters represented by one Unity unit.</summary>
        public double MetersPerUnityUnit { get; set; }

        /// <summary>Gets or sets whether a camera is created when none exists.</summary>
        public bool CreateCameraIfMissing { get; set; }

        /// <summary>Gets or sets whether a directional light is created when none exists.</summary>
        public bool CreateDirectionalLightIfMissing { get; set; }

        /// <summary>Gets or sets whether the bootstrap-only floor is created.</summary>
        public bool CreateBootstrapFloor { get; set; }

        /// <summary>Gets or sets the bootstrap-only floor width in meters.</summary>
        public double BootstrapFloorSizeMeters { get; set; }

        internal RenderingConfig Copy()
        {
            return new RenderingConfig
            {
                MetersPerUnityUnit = MetersPerUnityUnit,
                CreateCameraIfMissing = CreateCameraIfMissing,
                CreateDirectionalLightIfMissing = CreateDirectionalLightIfMissing,
                CreateBootstrapFloor = CreateBootstrapFloor,
                BootstrapFloorSizeMeters = BootstrapFloorSizeMeters
            };
        }
    }

    /// <summary>Contains scenario selection and bounded scenario data limits.</summary>
    public sealed class ScenarioConfig
    {
        /// <summary>Gets or sets whether a scenario is loaded at startup.</summary>
        public bool Enabled { get; set; }

        /// <summary>Gets or sets the selected stable scenario identifier.</summary>
        public string SelectedScenarioId { get; set; }

        /// <summary>Gets or sets the maximum number of scheduled events.</summary>
        public int MaximumScheduledEvents { get; set; }

        /// <summary>Gets or sets the maximum scenario-relative duration in ticks.</summary>
        public long MaximumDurationTicks { get; set; }

        internal ScenarioConfig Copy()
        {
            return new ScenarioConfig
            {
                Enabled = Enabled,
                SelectedScenarioId = SelectedScenarioId,
                MaximumScheduledEvents = MaximumScheduledEvents,
                MaximumDurationTicks = MaximumDurationTicks
            };
        }
    }

    /// <summary>Contains bounded game-only waypoint playback settings.</summary>
    public sealed class MovementConfig
    {
        /// <summary>Gets or sets the default dimensionless playback scale.</summary>
        public double DefaultPlaybackSpeedScale { get; set; }

        /// <summary>Gets or sets the minimum allowed playback scale.</summary>
        public double MinimumPlaybackSpeedScale { get; set; }

        /// <summary>Gets or sets the maximum allowed playback scale.</summary>
        public double MaximumPlaybackSpeedScale { get; set; }

        /// <summary>Gets or sets the maximum waypoint count in a profile.</summary>
        public int MaximumWaypointsPerProfile { get; set; }

        /// <summary>Gets or sets the maximum profile duration in ticks.</summary>
        public long MaximumProfileDurationTicks { get; set; }

        internal MovementConfig Copy()
        {
            return new MovementConfig
            {
                DefaultPlaybackSpeedScale = DefaultPlaybackSpeedScale,
                MinimumPlaybackSpeedScale = MinimumPlaybackSpeedScale,
                MaximumPlaybackSpeedScale = MaximumPlaybackSpeedScale,
                MaximumWaypointsPerProfile = MaximumWaypointsPerProfile,
                MaximumProfileDurationTicks = MaximumProfileDurationTicks
            };
        }
    }

    /// <summary>Describes the severity of a configuration diagnostic.</summary>
    public enum ConfigIssueSeverity
    {
        Information,
        Warning,
        Error
    }

    /// <summary>Describes the outcome of loading or recovering configuration.</summary>
    public enum ConfigLoadStatus
    {
        Loaded,
        CreatedFromDefaults,
        RecoveredWithDefaults,
        UnsupportedVersion,
        Failed
    }

    /// <summary>Describes one configuration validation or storage issue.</summary>
    public sealed class ConfigIssue
    {
        /// <summary>Initializes a configuration issue.</summary>
        public ConfigIssue(string keyPath, string issueCode, ConfigIssueSeverity severity, string message)
        {
            KeyPath = keyPath ?? throw new ArgumentNullException(nameof(keyPath));
            IssueCode = issueCode ?? throw new ArgumentNullException(nameof(issueCode));
            Message = message ?? throw new ArgumentNullException(nameof(message));
            Severity = severity;
        }

        /// <summary>Gets the JSON key path associated with the issue.</summary>
        public string KeyPath { get; }

        /// <summary>Gets a stable diagnostic code.</summary>
        public string IssueCode { get; }

        /// <summary>Gets the issue severity.</summary>
        public ConfigIssueSeverity Severity { get; }

        /// <summary>Gets a concise human-readable description.</summary>
        public string Message { get; }
    }

    /// <summary>Contains a normalized configuration and its validation issues.</summary>
    public sealed class ConfigValidationResult
    {
        internal ConfigValidationResult(GeoSimConfig normalizedConfig, bool isValid, IList<ConfigIssue> issues)
        {
            NormalizedConfig = normalizedConfig ?? throw new ArgumentNullException(nameof(normalizedConfig));
            IsValid = isValid;
            Issues = new List<ConfigIssue>(issues).AsReadOnly();
        }

        /// <summary>Gets the normalized configuration.</summary>
        public GeoSimConfig NormalizedConfig { get; }

        /// <summary>Gets whether the supplied configuration required no error recovery.</summary>
        public bool IsValid { get; }

        /// <summary>Gets the immutable validation issues.</summary>
        public IReadOnlyList<ConfigIssue> Issues { get; }
    }

    /// <summary>Contains the result of a configuration migration.</summary>
    public sealed class ConfigMigrationResult
    {
        internal ConfigMigrationResult(
            GeoSimConfig config,
            int sourceSchemaVersion,
            int targetSchemaVersion,
            bool isSuccess,
            bool isMigrated,
            IList<ConfigIssue> issues)
        {
            Config = config;
            SourceSchemaVersion = sourceSchemaVersion;
            TargetSchemaVersion = targetSchemaVersion;
            IsSuccess = isSuccess;
            IsMigrated = isMigrated;
            Issues = new List<ConfigIssue>(issues).AsReadOnly();
        }

        /// <summary>Gets the migrated configuration, or null when migration failed.</summary>
        public GeoSimConfig Config { get; }

        /// <summary>Gets the source schema version.</summary>
        public int SourceSchemaVersion { get; }

        /// <summary>Gets the target schema version.</summary>
        public int TargetSchemaVersion { get; }

        /// <summary>Gets whether migration succeeded.</summary>
        public bool IsSuccess { get; }

        /// <summary>Gets whether the schema version changed.</summary>
        public bool IsMigrated { get; }

        /// <summary>Gets migration diagnostics.</summary>
        public IReadOnlyList<ConfigIssue> Issues { get; }
    }

    /// <summary>Contains a configuration load, recovery, or default-creation result.</summary>
    public sealed class ConfigLoadResult
    {
        internal ConfigLoadResult(
            GeoSimConfig config,
            ConfigLoadStatus status,
            bool canStart,
            bool wasCreated,
            bool wasMigrated,
            bool saveAttempted,
            bool saveSucceeded,
            IList<ConfigIssue> issues)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
            Status = status;
            CanStart = canStart;
            WasCreated = wasCreated;
            WasMigrated = wasMigrated;
            SaveAttempted = saveAttempted;
            SaveSucceeded = saveSucceeded;
            Issues = new List<ConfigIssue>(issues).AsReadOnly();
        }

        /// <summary>Gets the usable in-memory configuration.</summary>
        public GeoSimConfig Config { get; }

        /// <summary>Gets the load or recovery status.</summary>
        public ConfigLoadStatus Status { get; }

        /// <summary>Gets whether the configuration can be used to create a world.</summary>
        public bool CanStart { get; }

        /// <summary>Gets whether defaults were created because no file existed.</summary>
        public bool WasCreated { get; }

        /// <summary>Gets whether a schema migration was applied.</summary>
        public bool WasMigrated { get; }

        /// <summary>Gets whether persistence was attempted.</summary>
        public bool SaveAttempted { get; }

        /// <summary>Gets whether the persistence attempt succeeded.</summary>
        public bool SaveSucceeded { get; }

        /// <summary>Gets the immutable load diagnostics.</summary>
        public IReadOnlyList<ConfigIssue> Issues { get; }
    }

    /// <summary>Contains the result of saving configuration.</summary>
    public sealed class ConfigSaveResult
    {
        internal ConfigSaveResult(bool succeeded, IList<ConfigIssue> issues)
        {
            Succeeded = succeeded;
            Issues = new List<ConfigIssue>(issues).AsReadOnly();
        }

        /// <summary>Gets whether the configuration was persisted successfully.</summary>
        public bool Succeeded { get; }

        /// <summary>Gets save diagnostics.</summary>
        public IReadOnlyList<ConfigIssue> Issues { get; }
    }

    /// <summary>Defines the storage boundary used by configuration repositories.</summary>
    public interface IConfigStorage
    {
        /// <summary>Checks whether the configuration file exists.</summary>
        bool Exists();

        /// <summary>Reads the complete configuration document.</summary>
        string ReadAllText();

        /// <summary>Atomically replaces the persisted configuration document.</summary>
        void WriteAtomically(string jsonText);
    }

    /// <summary>Defines the JSON codec used by configuration repositories.</summary>
    public interface IConfigJsonCodec
    {
        /// <summary>Deserializes configuration and returns unknown JSON keys.</summary>
        GeoSimConfig Deserialize(string jsonText, out IReadOnlyList<string> unknownKeys);

        /// <summary>Serializes a validated configuration as JSON.</summary>
        string Serialize(GeoSimConfig config);
    }
}
