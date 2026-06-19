using System;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Environment
{
    /// <summary>Owns the initial terrain snapshot and its query provider for one world.</summary>
    public sealed class TerrainService : IDisposable
    {
        private readonly SimulationWorld _world;
        private readonly ProceduralTerrainBuilder _builder;
        private TerrainHeightField _field;
        private bool _buildAttempted;
        private bool _disposed;
        private ulong _lastRevision;

        /// <summary>Creates and registers a world-owned terrain service.</summary>
        /// <param name="world">Ready world that owns deterministic services.</param>
        /// <param name="geodesicCalculator">Approved WGS84 geodesic calculator.</param>
        public TerrainService(SimulationWorld world, GeodesicCalculator geodesicCalculator)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _builder = new ProceduralTerrainBuilder(geodesicCalculator);
            if (_world.State != SimulationWorldState.Ready)
            {
                throw new InvalidOperationException("Terrain service registration requires a ready world.");
            }

            _world.RegisterService(this);
        }

        /// <summary>Gets the active revision, or the default revision before a build.</summary>
        public TerrainRevision CurrentRevision { get { return _field == null ? default(TerrainRevision) : _field.Revision; } }
        /// <summary>Gets the immutable active field, or null before a build.</summary>
        public TerrainHeightField CurrentField { get { return _field; } }
        internal TerrainHeightField ActiveField { get { return _disposed ? null : _field; } }

        /// <summary>Builds the initial terrain snapshot once without publishing partial data.</summary>
        /// <param name="config">Terrain configuration to validate and build.</param>
        /// <returns>Build result status and field.</returns>
        /// <exception cref="ArgumentNullException">The configuration is null.</exception>
        public TerrainBuildResult BuildInitial(TerrainConfig config)
        {
            EnsureNotDisposed();
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (_world.State != SimulationWorldState.Ready)
            {
                return new TerrainBuildResult(TerrainBuildStatus.WorldNotReady, null);
            }

            if (_buildAttempted)
            {
                return new TerrainBuildResult(TerrainBuildStatus.AlreadyBuilt, null);
            }

            _buildAttempted = true;
            TerrainConfig validated = Validate(config);
            if (validated == null)
            {
                _world.Logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.InitializationError,
                    nameof(TerrainService),
                    "P2.Terrain.BuildFailed",
                    "Terrain configuration validation failed.");
                return new TerrainBuildResult(TerrainBuildStatus.InvalidConfiguration, null);
            }

            _world.Logger.Log(
                SimulationLogLevel.Information,
                SimulationLogCategory.InitializationError,
                nameof(TerrainService),
                "P2.Terrain.BuildStarted",
                "Terrain generation started.");
            try
            {
                if (_lastRevision == ulong.MaxValue)
                {
                    throw new OverflowException("Terrain revision space is exhausted.");
                }

                var revision = new TerrainRevision(++_lastRevision);
                IRandomStream stream = validated.Features.Count > 0 || validated.GeneratedFeatureCount == 0
                    ? null
                    : _world.Random.GetStream("terrain.height");
                TerrainHeightField field = _builder.Build(validated, stream, revision);
                _field = field;
                _world.Logger.Log(
                    SimulationLogLevel.Information,
                    SimulationLogCategory.InitializationError,
                    nameof(TerrainService),
                    "P2.Terrain.BuildCompleted",
                    "Terrain generation completed with revision " + field.Revision
                        + ", configuration fingerprint " + field.ConfigFingerprint.ToString("X16", System.Globalization.CultureInfo.InvariantCulture)
                        + ", and field fingerprint " + field.Fingerprint.ToString("X16", System.Globalization.CultureInfo.InvariantCulture) + ".");
                return new TerrainBuildResult(TerrainBuildStatus.Built, field);
            }
            catch (Exception exception)
            {
                _world.Logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.InitializationError,
                    nameof(TerrainService),
                    "P2.Terrain.BuildFailed",
                    "Terrain generation failed.",
                    exception: exception);
                return new TerrainBuildResult(TerrainBuildStatus.GenerationFailed, null);
            }
        }

        /// <summary>Gets a height provider for the current snapshot.</summary>
        /// <returns>A provider that returns NotReady until an initial field exists.</returns>
        public TerrainHeightProvider GetHeightProvider()
        {
            EnsureNotDisposed();
            return new TerrainHeightProvider(this);
        }

        /// <summary>Releases the active field and makes providers return no active snapshot.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _field = null;
        }

        private static TerrainConfig Validate(TerrainConfig terrain)
        {
            if (terrain.Features == null)
            {
                return null;
            }

            var defaults = new GeoSimDefaultConfig();
            GeoSimConfig config = defaults.CreateDefaults();
            config.Terrain = terrain;
            if (config.Terrain.Center == null)
            {
                return null;
            }

            config.Geography.ReferenceOrigin = config.Terrain.Center;
            ConfigValidationResult result = new ConfigValidator(defaults).ValidateAndNormalize(config);
            return result.IsValid ? result.NormalizedConfig.Terrain : null;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TerrainService));
            }
        }
    }
}
