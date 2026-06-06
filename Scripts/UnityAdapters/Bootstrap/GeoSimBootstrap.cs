using System;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Configuration;
using GeoSim.UnityAdapters.Rendering;
using UnityEngine;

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

            try
            {
                var logSink = new UnitySimulationLogSink();
                var worldFactory = new SimulationWorldFactory(logSink, validator);
                _world = worldFactory.Create(loadResult.Config);
                GeoReference = new GeoReference(loadResult.Config.Geography.ReferenceOrigin);
                RenderCoordinateAdapter = new RenderCoordinateAdapter(
                    GeoReference,
                    loadResult.Config.Rendering.MetersPerUnityUnit);
                _sceneBuilder = new BootstrapSceneBuilder(_world.Logger, loadResult.Config.Rendering);
                _sceneBuilder.Build(transform);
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
            if (_world != null)
            {
                _world.Dispose();
                _world = null;
            }

            if (_sceneBuilder != null)
            {
                _sceneBuilder.Dispose();
                _sceneBuilder = null;
            }

            GeoReference = null;
            RenderCoordinateAdapter = null;
        }
    }
}
