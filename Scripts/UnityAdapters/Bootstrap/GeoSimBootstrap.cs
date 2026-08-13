using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Scenario;
using GeoSim.Domain.Sensors;
using GeoSim.Environment;
using GeoSim.Environment.Command;
using GeoSim.Environment.Communication;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;
using GeoSim.Environment.Tracking;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Configuration;
using GeoSim.UnityAdapters.Engagement;
using GeoSim.UnityAdapters.Rendering;
using GeoSim.UnityAdapters.Scenario;
using GeoSim.UnityAdapters.Sensors;
using UnityEngine;
using EntityId = GeoSim.Core.EntityId;

namespace GeoSim.UnityAdapters.Bootstrap
{
    /// <summary>
    /// Composes runtime services and owns their Unity lifecycle.
    /// </summary>
    public sealed class GeoSimBootstrap : MonoBehaviour
    {
        private static GeoSimBootstrap _activeInstance;

        private SimulationWorld _world;
        private BootstrapSceneBuilder _sceneBuilder;
        private TerrainService _terrainService;
        private EntityFactory _entityFactory;
        private ScenarioSpawner _scenarioSpawner;
        private ScenarioRunController _scenarioRunController;
        private TrackingCommunicationRuntime _trackingRuntime;
        private CommandCenterController _commandCenterController;
        private TerrainVisualAdapter _terrainVisualAdapter;
        private EntityVisualAdapter _entityVisualAdapter;
        private SubscriptionToken _entityLifecycleSubscription;
        private bool _initializationAttempted;

        /// <summary>Gets the currently active bootstrap, if one has initialized.</summary>
        public static GeoSimBootstrap ActiveInstance
        {
            get { return _activeInstance; }
        }

        /// <summary>Gets the active simulation world, or null until initialization succeeds.</summary>
        public SimulationWorld World
        {
            get { return _world; }
        }

        /// <summary>Gets the fixed technical reference used by the render adapter.</summary>
        public GeoReference GeoReference { get; private set; }

        /// <summary>Gets the one-way geographic-to-Unity adapter.</summary>
        public RenderCoordinateAdapter RenderCoordinateAdapter { get; private set; }

        /// <summary>Gets the selected Scenario run controller, when Scenario mode is enabled.</summary>
        public ScenarioRunController ScenarioRunController { get { return _scenarioRunController; } }

        /// <summary>Gets the central estimate-only Track feed when tracking services are configured.</summary>
        public ITrackFeed TrackFeed { get { return _trackingRuntime == null ? null : _trackingRuntime.FusionService; } }

        /// <summary>Gets the read-only Command Center contract when configured.</summary>
        public ICommandCenterView CommandCenterView { get { return _commandCenterController; } }

        /// <summary>Gets the queued Command Center commands when configured.</summary>
        public ICommandCenterCommands CommandCenterCommands { get { return _commandCenterController; } }

        private void Awake()
        {
            if (_activeInstance != null && _activeInstance != this)
            {
                enabled = false;
                Debug.LogWarning("A duplicate GeoSim bootstrap was disabled; the active world was preserved.", this);
                return;
            }

            _activeInstance = this;
            DontDestroyOnLoad(gameObject);
            Initialize();
        }

        private void Update()
        {
            if (_world == null || _world.State != SimulationWorldState.Running && _world.State != SimulationWorldState.Paused)
            {
                return;
            }

            try
            {
                _world.AdvanceFrame(Time.unscaledDeltaTime);
            }
            catch (Exception exception)
            {
                _world.Logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.CoreError,
                    nameof(GeoSimBootstrap),
                    "bootstrap.frame.failed",
                    "The simulation frame could not be advanced.",
                    exception: exception);
                _world.Dispose();
            }
        }

        private void OnDestroy()
        {
            DisposeOwnedServices();
            if (_activeInstance == this)
            {
                _activeInstance = null;
            }
        }

        internal static void ResetActiveInstance()
        {
            _activeInstance = null;
        }

        private void Initialize()
        {
            if (_initializationAttempted)
            {
                return;
            }

            _initializationAttempted = true;
            var defaults = new GeoSimDefaultConfig();
            var validator = new ConfigValidator(defaults);
            var codec = new ConfigJsonCodec(defaults);
            var storage = new UnityPersistentConfigStorage("GeoSim", "config.json");
            var repository = new ConfigRepository(storage, codec, validator, defaults, new ConfigMigration());
            ConfigLoadResult loadResult = repository.LoadOrCreate();
            foreach (ConfigIssue issue in loadResult.Issues)
            {
                LogConfigIssue(issue);
            }

            if (!loadResult.CanStart)
            {
                Debug.LogError("GeoSim initialization stopped because no valid configuration is available.", this);
                return;
            }

            GeoSimConfig effectiveConfig = loadResult.Config;
            ScenarioDefinition scenarioDefinition = null;
            ScenarioPlan scenarioPlan = null;
            ScenarioValidator scenarioValidator = null;
            if (loadResult.Config.Scenario != null && loadResult.Config.Scenario.Enabled)
            {
                var scenarioRepository = new ScenarioRepository(
                    new ScenarioFileStorage(Application.persistentDataPath),
                    new ScenarioJsonCodec());
                ScenarioLoadResult scenarioLoad = scenarioRepository.Load(loadResult.Config.Scenario.SelectedScenarioId);
                if (!scenarioLoad.IsSuccess)
                {
                    Debug.LogError(
                        "GeoSim initialization stopped because the selected Scenario could not be loaded: ["
                        + scenarioLoad.IssueCode + "] " + scenarioLoad.Message,
                        this);
                    return;
                }

                scenarioDefinition = scenarioLoad.Definition;
                var geodesicCalculator = new GeodesicCalculator();
                scenarioValidator = new ScenarioValidator(geodesicCalculator);
                ScenarioValidationResult staticValidation = scenarioValidator.ValidateStatic(
                    scenarioDefinition,
                    loadResult.Config);
                if (!staticValidation.IsValid)
                {
                    foreach (ScenarioValidationIssue issue in staticValidation.Issues)
                    {
                        Debug.LogError("Scenario " + issue.Path + " [" + issue.Code + "]: " + issue.Message, this);
                    }

                    Debug.LogError("GeoSim initialization stopped because the Scenario definition is invalid.", this);
                    return;
                }

                effectiveConfig = new ScenarioConfigResolver().Resolve(loadResult.Config, scenarioDefinition);
                ConfigValidationResult effectiveValidation = validator.ValidateAndNormalize(effectiveConfig);
                if (!effectiveValidation.IsValid)
                {
                    foreach (ConfigIssue issue in effectiveValidation.Issues)
                    {
                        LogConfigIssue(issue);
                    }

                    Debug.LogError("GeoSim initialization stopped because the effective Scenario configuration is invalid.", this);
                    return;
                }

                effectiveConfig = effectiveValidation.NormalizedConfig;
            }

            try
            {
                var logSink = new UnitySimulationLogSink();
                var worldFactory = new SimulationWorldFactory(logSink, validator);
                _world = worldFactory.Create(effectiveConfig);
                if (scenarioDefinition != null)
                {
                    _world.Logger.Log(
                        SimulationLogLevel.Information,
                        SimulationLogCategory.InitializationError,
                        nameof(GeoSimBootstrap),
                        "P3.Scenario.Loaded",
                        "Selected Scenario " + scenarioDefinition.ScenarioId + " was loaded.");
                }

                GeoReference = new GeoReference(effectiveConfig.Geography.ReferenceOrigin);
                RenderCoordinateAdapter = new RenderCoordinateAdapter(
                    GeoReference,
                    effectiveConfig.Rendering.MetersPerUnityUnit);
                _terrainService = new TerrainService(_world, new GeodesicCalculator());
                _entityFactory = new EntityFactory(_world, effectiveConfig);
                RenderingConfig rendering = CreateRuntimeRenderingConfig(
                    effectiveConfig.Rendering,
                    effectiveConfig.Terrain.Enabled);
                _sceneBuilder = new BootstrapSceneBuilder(_world.Logger, rendering);
                _sceneBuilder.Build(transform);
                TerrainConfig terrain = effectiveConfig.Terrain;
                _entityVisualAdapter = new EntityVisualAdapter(
                    RenderCoordinateAdapter,
                    _sceneBuilder.VisualRoot,
                    _world.Logger,
                    terrain.ContactLayerName,
                    terrain.VisualOnlyLayerName);
                _entityLifecycleSubscription = _world.EventBus.Subscribe<EntityLifecycleChangedEvent>(OnEntityLifecycleChanged);
                if (terrain.Enabled)
                {
                    TerrainBuildResult terrainBuild = _terrainService.BuildInitial(terrain);
                    if (!terrainBuild.Succeeded)
                    {
                        throw new InvalidOperationException("Terrain generation failed with status " + terrainBuild.Status + ".");
                    }

                    _terrainVisualAdapter = new TerrainVisualAdapter(_world.Logger);
                    string colliderLayer = terrain.ColliderEnabled ? terrain.ColliderLayerName : null;
                    if (!_terrainVisualAdapter.Create(
                        terrainBuild.Field,
                        RenderCoordinateAdapter,
                        _sceneBuilder.VisualRoot,
                        colliderLayer))
                    {
                        throw new InvalidOperationException("Terrain visual creation failed.");
                    }
                }

                if (scenarioDefinition != null)
                {
                    var geodesicCalculator = new GeodesicCalculator();
                    ScenarioValidationResult scenarioValidation = scenarioValidator.Validate(
                        scenarioDefinition,
                        effectiveConfig,
                        _terrainService.GetHeightProvider());
                    if (!scenarioValidation.IsValid)
                    {
                        foreach (ScenarioValidationIssue issue in scenarioValidation.Issues)
                        {
                            Debug.LogError("Scenario " + issue.Path + " [" + issue.Code + "]: " + issue.Message, this);
                            _world.Logger.Log(
                                SimulationLogLevel.Error,
                                SimulationLogCategory.InitializationError,
                                nameof(ScenarioValidator),
                                "P3.Scenario.Rejected",
                                issue.Path + " [" + issue.Code + "]: " + issue.Message);
                        }

                        throw new InvalidOperationException("Scenario validation failed before entity identifiers were allocated.");
                    }

                    scenarioPlan = scenarioValidation.Plan;
                    var movementController = new MovementController(
                        _world,
                        scenarioPlan,
                        effectiveConfig.Movement,
                        geodesicCalculator);
                    _scenarioSpawner = new ScenarioSpawner(
                        _world,
                        scenarioPlan,
                        _entityFactory,
                        movementController);
                    if (!_scenarioSpawner.SpawnInitial())
                    {
                        throw new InvalidOperationException("Initial Scenario entity creation failed.");
                    }

                    _scenarioRunController = new ScenarioRunController(
                        _world,
                        scenarioPlan,
                        _scenarioSpawner,
                        movementController);
                    var scenarioEventScheduler = new ScenarioEventScheduler(
                        scenarioPlan,
                        _scenarioSpawner,
                        movementController,
                        _scenarioRunController);
                    var visualSyncSystem = new ScenarioVisualSyncSystem(_scenarioSpawner, _entityVisualAdapter);
                    visualSyncSystem.SynchronizeCurrentEntities();
                    if (!_scenarioRunController.Start())
                    {
                        throw new InvalidOperationException("Scenario startup failed.");
                    }

                    _world.Loop.RegisterSystem(scenarioEventScheduler);
                    _world.Loop.RegisterSystem(movementController);
                    _world.Loop.RegisterSystem(visualSyncSystem);
                    _world.Loop.RegisterSystem(_scenarioRunController);
                }

                List<RadarSensor> radarSensors = CreateRadarSensors(
                    effectiveConfig,
                    scenarioDefinition,
                    _scenarioSpawner,
                    _entityVisualAdapter);
                var sensorCollection = new SensorCollection(radarSensors);
                _world.RegisterService(sensorCollection);
                var radarScanQuerySystem = new RadarScanQuerySystem(sensorCollection.Sensors);
                _world.Loop.RegisterSystem(new PhysicsSyncSystem());
                _world.Loop.RegisterSystem(radarScanQuerySystem);
                _world.Loop.RegisterSystem(new ObservationErrorSystem(
                    radarScanQuerySystem,
                    new ObservationErrorModel(new GeodesicCalculator())));
                ConfigureTrackingCommunication(effectiveConfig, scenarioDefinition, _scenarioSpawner);
                ConfigureEngagement(effectiveConfig, scenarioDefinition, _scenarioSpawner, scenarioPlan);
                _world.Start();
            }
            catch (Exception exception)
            {
                if (_world != null)
                {
                    _world.Logger.Log(
                        SimulationLogLevel.Error,
                        SimulationLogCategory.InitializationError,
                        nameof(GeoSimBootstrap),
                        "bootstrap.initialization.failed",
                        "GeoSim initialization failed and owned resources were rolled back.",
                        exception: exception);
                }
                else
                {
                    Debug.LogException(exception, this);
                }

                DisposeOwnedServices();
            }
        }

        private void LogConfigIssue(ConfigIssue issue)
        {
            string text = "[" + issue.IssueCode + "] " + issue.KeyPath + ": " + issue.Message;
            if (issue.Severity == ConfigIssueSeverity.Error)
            {
                Debug.LogError(text, this);
            }
            else if (issue.Severity == ConfigIssueSeverity.Warning)
            {
                Debug.LogWarning(text, this);
            }
            else
            {
                Debug.Log(text, this);
            }
        }

        private void DisposeOwnedServices()
        {
            if (_entityLifecycleSubscription != null)
            {
                _entityLifecycleSubscription.Dispose();
                _entityLifecycleSubscription = null;
            }

            if (_commandCenterController != null)
            {
                _commandCenterController.Dispose();
                _commandCenterController = null;
            }

            if (_entityVisualAdapter != null)
            {
                _entityVisualAdapter.Dispose();
                _entityVisualAdapter = null;
            }

            if (_terrainVisualAdapter != null)
            {
                _terrainVisualAdapter.Dispose();
                _terrainVisualAdapter = null;
            }

            if (_sceneBuilder != null)
            {
                _sceneBuilder.Dispose();
                _sceneBuilder = null;
            }

            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            _entityFactory = null;
            _scenarioSpawner = null;
            _scenarioRunController = null;
            _trackingRuntime = null;
            _terrainService = null;
            GeoReference = null;
            RenderCoordinateAdapter = null;
        }

        private void OnEntityLifecycleChanged(EntityLifecycleChangedEvent lifecycleEvent)
        {
            if (_entityVisualAdapter == null)
            {
                return;
            }

            if (lifecycleEvent.State == EntityLifecycleState.Removed)
            {
                _entityVisualAdapter.Destroy(lifecycleEvent.EntityId);
                return;
            }

            IEntityIdentity identity;
            if (_world.EntityRegistry.TryGet(lifecycleEvent.EntityId, out identity))
            {
                SimEntity entity = identity as SimEntity;
                if (entity != null && !_entityVisualAdapter.Synchronize(entity))
                {
                    _entityVisualAdapter.Create(entity);
                }
            }
        }

        private static RenderingConfig CreateRuntimeRenderingConfig(RenderingConfig source, bool terrainEnabled)
        {
            return new RenderingConfig
            {
                MetersPerUnityUnit = source.MetersPerUnityUnit,
                CreateCameraIfMissing = source.CreateCameraIfMissing,
                CreateDirectionalLightIfMissing = source.CreateDirectionalLightIfMissing,
                CreateBootstrapFloor = !terrainEnabled && source.CreateBootstrapFloor,
                BootstrapFloorSizeMeters = source.BootstrapFloorSizeMeters
            };
        }

        private void ConfigureTrackingCommunication(
            GeoSimConfig config,
            ScenarioDefinition scenarioDefinition,
            ScenarioSpawner scenarioSpawner)
        {
            bool hasConfiguredSensors = config.Sensors != null
                && config.Sensors.RadarInstances != null
                && config.Sensors.RadarInstances.Count > 0;
            bool hasConfiguredLinks = config.Communication != null
                && config.Communication.Links != null
                && config.Communication.Links.Count > 0;
            bool hasConfiguredCommandCenter = config.Command != null
                && !string.IsNullOrEmpty(config.Command.FacilityInstanceKey);
            if (!hasConfiguredSensors && !hasConfiguredLinks && !hasConfiguredCommandCenter)
            {
                return;
            }

            if (scenarioDefinition == null || scenarioSpawner == null)
            {
                throw new InvalidOperationException("Tracking and communication settings require an enabled Scenario.");
            }

            var facilityEndpoints = new List<EntityId>();
            var commandCenters = new List<EntityId>();
            foreach (SimEntity entity in scenarioSpawner.GetEntitiesSnapshot())
            {
                if (!(entity is FacilityEntity))
                {
                    continue;
                }

                facilityEndpoints.Add(entity.Id);
                if (entity.Kind == EntityKind.CommandCenterFacility)
                {
                    commandCenters.Add(entity.Id);
                }
            }

            if (commandCenters.Count != 1)
            {
                throw new InvalidOperationException(
                    "Tracking and communication require exactly one tick-zero CommandCenterFacility.");
            }

            var sensorBindings = new List<SensorTrackingBinding>();
            if (config.Sensors != null && config.Sensors.RadarInstances != null)
            {
                var orderedSensors = new List<RadarSensorInstanceConfig>(config.Sensors.RadarInstances);
                orderedSensors.Sort((left, right) => string.CompareOrdinal(left.SensorId, right.SensorId));
                foreach (RadarSensorInstanceConfig instance in orderedSensors)
                {
                    EntityId facilityId;
                    SimEntity facility;
                    if (!scenarioSpawner.TryGetEntityId(instance.FacilityInstanceKey, out facilityId)
                        || !scenarioSpawner.TryGetEntity(instance.FacilityInstanceKey, out facility)
                        || !(facility is FacilityEntity))
                    {
                        throw new InvalidOperationException(
                            "Sensor " + instance.SensorId + " does not resolve to a tick-zero reporting Facility.");
                    }

                    sensorBindings.Add(new SensorTrackingBinding(
                        new SensorId(instance.SensorId),
                        facilityId,
                        config.Sensors.Radar.RangeErrorMaxMeters,
                        config.Sensors.Radar.BearingErrorMaxDegrees,
                        config.Sensors.Radar.ElevationErrorMaxDegrees));
                }
            }

            var linkBindings = new List<CommunicationLinkBinding>();
            if (config.Communication != null && config.Communication.Links != null)
            {
                foreach (CommunicationLinkConfig link in config.Communication.Links)
                {
                    EntityId sourceFacilityId;
                    EntityId destinationFacilityId;
                    SimEntity sourceFacility;
                    SimEntity destinationFacility;
                    if (!scenarioSpawner.TryGetEntityId(link.SourceFacilityInstanceKey, out sourceFacilityId)
                        || !scenarioSpawner.TryGetEntity(link.SourceFacilityInstanceKey, out sourceFacility)
                        || !(sourceFacility is FacilityEntity)
                        || !scenarioSpawner.TryGetEntityId(link.DestinationFacilityInstanceKey, out destinationFacilityId)
                        || !scenarioSpawner.TryGetEntity(link.DestinationFacilityInstanceKey, out destinationFacility)
                        || !(destinationFacility is FacilityEntity))
                    {
                        _world.Logger.Log(
                            SimulationLogLevel.Warning,
                            SimulationLogCategory.ConfigurationError,
                            nameof(GeoSimBootstrap),
                            "communication.link.endpoint.unresolved",
                            "A configured communication link was disabled because an endpoint did not resolve to a tick-zero Facility.");
                        continue;
                    }

                    linkBindings.Add(new CommunicationLinkBinding(
                        sourceFacilityId,
                        destinationFacilityId,
                        link.ConnectionState));
                }
            }

            _trackingRuntime = new TrackingCommunicationRuntime(
                _world,
                config,
                commandCenters[0],
                facilityEndpoints,
                linkBindings,
                sensorBindings,
                new GeodesicCalculator());
            try
            {
                _world.RegisterService(_trackingRuntime);
            }
            catch
            {
                _trackingRuntime.Dispose();
                _trackingRuntime = null;
                throw;
            }
        }

        private void ConfigureEngagement(
            GeoSimConfig config,
            ScenarioDefinition scenarioDefinition,
            ScenarioSpawner scenarioSpawner,
            ScenarioPlan scenarioPlan)
        {
            if (config.Command == null || string.IsNullOrEmpty(config.Command.FacilityInstanceKey))
            {
                return;
            }

            if (scenarioDefinition == null
                || scenarioSpawner == null
                || scenarioPlan == null
                || _trackingRuntime == null
                || _entityFactory == null)
            {
                throw new InvalidOperationException("Command settings require a selected Scenario and central Track feed.");
            }

            SimEntity commandEntity;
            if (!scenarioSpawner.TryGetEntity(config.Command.FacilityInstanceKey, out commandEntity)
                || !(commandEntity is CommandCenterFacility)
                || commandEntity.LifecycleState != EntityLifecycleState.Active
                || !((FacilityEntity)commandEntity).IsOperational)
            {
                throw new InvalidOperationException("The configured Command Center instance did not resolve to one active CommandCenterFacility.");
            }

            var launchers = new List<LauncherController>();
            var boundInstances = new HashSet<string>(StringComparer.Ordinal);
            foreach (LauncherProfileConfig binding in config.Launcher.ProfileByInstanceKey)
            {
                SimEntity launcherEntity;
                if (!scenarioSpawner.TryGetEntity(binding.InstanceKey, out launcherEntity)
                    || !(launcherEntity is LauncherFacility)
                    || launcherEntity.LifecycleState != EntityLifecycleState.Active
                    || !((FacilityEntity)launcherEntity).IsOperational)
                {
                    LogEngagementBindingIssue(
                        binding.InstanceKey,
                        "The Launcher profile binding does not resolve to an active LauncherFacility.");
                    continue;
                }

                if (!boundInstances.Add(binding.InstanceKey))
                {
                    LogEngagementBindingIssue(binding.InstanceKey, "The Launcher instance is bound more than once.");
                    continue;
                }

                var profileId = new MovementProfileId(binding.ProfileId);
                MovementProfileDefinition profile;
                if (!scenarioPlan.MovementProfiles.TryGetValue(profileId, out profile)
                    || profile.Waypoints.Count == 0
                    || !profile.Waypoints[0].Position.Equals(launcherEntity.Position))
                {
                    LogEngagementBindingIssue(
                        binding.InstanceKey,
                        "The configured presentation profile is missing or does not begin at the Launcher Facility position.");
                    continue;
                }

                launchers.Add(new LauncherController(
                    launcherEntity.Id,
                    profileId,
                    new LaunchInventory(config.Launcher.InitialInventory, config.Launcher.MaximumInventory),
                    new FacilityLauncherPoseProvider((FacilityEntity)launcherEntity)));
            }

            foreach (ValidatedScenarioInstance scenarioInstance in scenarioPlan.Instances)
            {
                if (scenarioInstance.Definition.SpawnTick != 0
                    || !boundInstances.Contains(scenarioInstance.Definition.InstanceKey))
                {
                    continue;
                }

                EntityDefinition definition;
                SimEntity entity;
                if (scenarioPlan.EntityDefinitions.TryGetValue(scenarioInstance.Definition.DefinitionId, out definition)
                    && definition is FacilityDefinition
                    && ((FacilityDefinition)definition).FacilityKind == FacilityKind.Launcher
                    && scenarioSpawner.TryGetEntity(scenarioInstance.Definition.InstanceKey, out entity)
                    && entity.LifecycleState == EntityLifecycleState.Active
                    && ((FacilityEntity)entity).IsOperational)
                {
                    LogEngagementBindingIssue(
                        scenarioInstance.Definition.InstanceKey,
                        "An active LauncherFacility has no profile binding.");
                }
            }

            if (launchers.Count == 0)
            {
                throw new InvalidOperationException("No configured Launcher instance has a valid presentation profile.");
            }

            var missionController = new InterceptorMissionController(
                _world,
                scenarioPlan,
                _entityFactory,
                config.Movement,
                config.Launcher.InterceptorDefinitionId,
                config.Mission.TimeoutTicks,
                _entityVisualAdapter,
                new GeodesicCalculator());
            CommandCenterController commandController = null;
            try
            {
                var resolver = new EngagementResolver(
                    config.GameRule,
                    config.SchemaVersion,
                    _world.Random.GetStream(EngagementResolver.RandomStreamKey));
                commandController = new CommandCenterController(
                    _world,
                    (CommandCenterFacility)commandEntity,
                    _trackingRuntime.FusionService,
                    launchers,
                    missionController,
                    config.Command,
                    config.Launcher,
                    config.Mission,
                    resolver,
                    config.Command.ResultHistoryCapacity);
                _world.RegisterService(commandController);
                _world.Loop.RegisterSystem(missionController.MovementSystem);
                _world.Loop.RegisterSystem(missionController);
                _world.Loop.RegisterSystem(commandController);
                _world.Loop.RegisterSystem(commandController.ResolutionSystem);
                _commandCenterController = commandController;
            }
            catch
            {
                if (commandController != null)
                {
                    commandController.Dispose();
                }
                else
                {
                    missionController.Dispose();
                    foreach (LauncherController launcher in launchers)
                    {
                        launcher.Dispose();
                    }
                }

                throw;
            }
        }

        private void LogEngagementBindingIssue(string instanceKey, string message)
        {
            _world.Logger.Log(
                SimulationLogLevel.Error,
                SimulationLogCategory.ConfigurationError,
                nameof(GeoSimBootstrap),
                "P6.Configuration.LauncherBindingRejected",
                "Launcher instance " + instanceKey + " was not bound: " + message);
        }

        private List<RadarSensor> CreateRadarSensors(
            GeoSimConfig config,
            ScenarioDefinition scenarioDefinition,
            ScenarioSpawner scenarioSpawner,
            EntityVisualAdapter visualAdapter)
        {
            var sensors = new List<RadarSensor>();
            IList<RadarSensorInstanceConfig> instances = config.Sensors.RadarInstances;
            if (instances.Count == 0)
            {
                return sensors;
            }

            if (scenarioDefinition == null || scenarioSpawner == null)
            {
                throw new InvalidOperationException("Configured sensors require an enabled Scenario with initial Facility instances.");
            }

            var orderedInstances = new List<RadarSensorInstanceConfig>(instances);
            orderedInstances.Sort((left, right) => string.CompareOrdinal(left.SensorId, right.SensorId));
            var querySettings = new PhysicsQuerySettings(config.Terrain, config.Rendering);
            Physics.SyncTransforms();
            var bindings = new List<SensorBinding>(orderedInstances.Count);

            try
            {
                foreach (RadarSensorInstanceConfig instance in orderedInstances)
                {
                    SimEntity entity;
                    if (!scenarioSpawner.TryGetEntity(instance.FacilityInstanceKey, out entity)
                        || !(entity is FacilityEntity))
                    {
                        throw new InvalidOperationException(
                            "Sensor " + instance.SensorId + " does not resolve to a tick-zero Facility instance.");
                    }

                    Collider ownCollider;
                    if (!visualAdapter.TryGetContactCollider(entity.Id, out ownCollider))
                    {
                        throw new InvalidOperationException(
                            "The owning Facility collider is unavailable for sensor " + instance.SensorId + ".");
                    }

                    var mountValidator = new UnityPhysicsQueryAdapter(
                        RenderCoordinateAdapter,
                        querySettings,
                        new[] { ownCollider },
                        _world.Logger,
                        new SensorId(instance.SensorId));
                    try
                    {
                        mountValidator.ValidateMountOutsideTerrain(entity.Position);
                    }
                    finally
                    {
                        mountValidator.Dispose();
                    }

                    bindings.Add(new SensorBinding(
                        instance,
                        (FacilityEntity)entity,
                        ownCollider));
                }

                foreach (SensorBinding binding in bindings)
                {
                    RadarSensorInstanceConfig instance = binding.Instance;
                    var sensorId = new SensorId(instance.SensorId);
                    var queryAdapter = new UnityPhysicsQueryAdapter(
                        RenderCoordinateAdapter,
                        querySettings,
                        new[] { binding.OwnCollider },
                        _world.Logger,
                        sensorId);
                    try
                    {
                        sensors.Add(new RadarSensor(
                            instance,
                            config.Sensors.Radar,
                            new SensorPoseProvider(binding.Facility),
                            queryAdapter,
                            _world.Random.GetStream("sensor.observation-error." + instance.SensorId),
                            _world.Context));
                        queryAdapter = null;
                    }
                    finally
                    {
                        if (queryAdapter != null)
                        {
                            queryAdapter.Dispose();
                        }
                    }
                }

                return sensors;
            }
            catch
            {
                for (int index = sensors.Count - 1; index >= 0; index--)
                {
                    sensors[index].Dispose();
                }

                throw;
            }
        }

        private sealed class SensorBinding
        {
            public SensorBinding(
                RadarSensorInstanceConfig instance,
                FacilityEntity facility,
                Collider ownCollider)
            {
                Instance = instance;
                Facility = facility;
                OwnCollider = ownCollider;
            }

            public RadarSensorInstanceConfig Instance { get; }
            public FacilityEntity Facility { get; }
            public Collider OwnCollider { get; }
        }
    }
}
