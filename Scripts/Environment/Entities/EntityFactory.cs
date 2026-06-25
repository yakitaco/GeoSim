using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Geography;

namespace GeoSim.Domain.Entities
{
    /// <summary>Creates, registers, and removes domain entities owned by one world.</summary>
    public sealed class EntityFactory : IDisposable
    {
        private readonly SimulationWorld _world;
        private readonly GeoSimConfig _config;
        private readonly Dictionary<EntityId, SimEntity> _entities = new Dictionary<EntityId, SimEntity>();
        private bool _disposed;

        /// <summary>Creates and registers a world-owned entity factory.</summary>
        /// <param name="world">Ready world that owns identifiers and registry.</param>
        /// <param name="validatedConfig">Validated configuration used for initial defaults.</param>
        public EntityFactory(SimulationWorld world, GeoSimConfig validatedConfig)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            if (validatedConfig == null)
            {
                throw new ArgumentNullException(nameof(validatedConfig));
            }

            if (_world.State != SimulationWorldState.Ready)
            {
                throw new InvalidOperationException("Entity factory registration requires a ready world.");
            }

            ConfigValidationResult validation = new ConfigValidator(new GeoSimDefaultConfig()).ValidateAndNormalize(validatedConfig);
            if (!validation.IsValid)
            {
                throw new ArgumentException("Configuration must be validated and normalized before factory creation.", nameof(validatedConfig));
            }

            _config = validation.NormalizedConfig;
            _world.RegisterService(this);
        }

        /// <summary>Gets the current entity count owned by this factory.</summary>
        public int Count { get { return _entities.Count; } }

        /// <summary>Creates and registers an entity using its definition and geographic position.</summary>
        /// <param name="definition">Validated immutable entity definition.</param>
        /// <param name="initialPosition">Authoritative WGS84 position.</param>
        /// <returns>Creation status and entity when successful.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public EntityCreationResult Create(EntityDefinition definition, GeoCoordinate initialPosition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            var context = new EntityCreationContext(0, 0.0, definition.DefinitionId);
            return Create(definition, initialPosition, context);
        }

        /// <summary>Creates and registers an entity with simulation-time metadata.</summary>
        /// <param name="definition">Validated immutable entity definition.</param>
        /// <param name="initialPosition">Authoritative WGS84 position.</param>
        /// <param name="context">Simulation tick, time, and source definition metadata.</param>
        /// <returns>Creation status and entity when successful.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public EntityCreationResult Create(
            EntityDefinition definition,
            GeoCoordinate initialPosition,
            EntityCreationContext context)
        {
            EnsureNotDisposed();
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (initialPosition == null)
            {
                throw new ArgumentNullException(nameof(initialPosition));
            }

            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (context.ConfigurationId != definition.DefinitionId)
            {
                return Reject(EntityCreationStatus.InvalidDefinition, "The creation context does not match the entity definition.");
            }

            if (_world.State != SimulationWorldState.Ready
                && _world.State != SimulationWorldState.Running
                && _world.State != SimulationWorldState.Paused)
            {
                return Reject(EntityCreationStatus.WorldNotReady, "The world is not ready.");
            }

            if (_entities.Count >= _config.EntityDefaults.MaximumEntities)
            {
                return Reject(EntityCreationStatus.CapacityReached, "The configured entity capacity has been reached.");
            }

            if (!IsSupportedDefinition(definition))
            {
                return Reject(EntityCreationStatus.InvalidDefinition, "The entity definition kind is unsupported.");
            }

            EntityId id;
            try
            {
                id = _world.EntityIdGenerator.NextId();
            }
            catch (OverflowException)
            {
                return Reject(EntityCreationStatus.IdExhausted, "The world entity identifier sequence is exhausted.");
            }

            double displayScale = GetDisplayScale(definition.Kind);
            SimEntity entity = definition.Create(id, initialPosition, displayScale, _config.EntityDefaults, context);
            if (!_world.EntityRegistry.Register(entity))
            {
                return Reject(EntityCreationStatus.RegistryRejected, "The world registry rejected the entity identity.");
            }

            entity.MarkRegistered();
            _entities.Add(id, entity);
            PublishLifecycle(entity);
            entity.MarkActive();
            PublishLifecycle(entity);
            if (string.Equals(_config.EntityDefaults.DefaultLifecycleState, "Disabled", StringComparison.Ordinal))
            {
                entity.MarkDisabled();
                PublishLifecycle(entity);
            }
            _world.Logger.Log(
                SimulationLogLevel.Information,
                SimulationLogCategory.CoreError,
                nameof(EntityFactory),
                "P2.Entity.Created",
                "Entity " + id + " was created.");
            return new EntityCreationResult(EntityCreationStatus.Success, entity);
        }

        /// <summary>Disables an active entity while retaining registry identity.</summary>
        /// <param name="entityId">Entity identifier to disable.</param>
        /// <returns>True when the state changed.</returns>
        public bool Disable(EntityId entityId)
        {
            EnsureNotDisposed();
            SimEntity entity;
            if (!_entities.TryGetValue(entityId, out entity) || entity.LifecycleState != EntityLifecycleState.Active)
            {
                return false;
            }

            entity.MarkDisabled();
            PublishLifecycle(entity);
            return true;
        }

        /// <summary>Activates a disabled entity.</summary>
        /// <param name="entityId">Entity identifier to activate.</param>
        /// <returns>True when the state changed.</returns>
        public bool Activate(EntityId entityId)
        {
            EnsureNotDisposed();
            SimEntity entity;
            if (!_entities.TryGetValue(entityId, out entity) || entity.LifecycleState != EntityLifecycleState.Disabled)
            {
                return false;
            }

            entity.MarkActive();
            PublishLifecycle(entity);
            return true;
        }

        /// <summary>Removes an entity and unregisters its identity exactly once.</summary>
        /// <param name="entityId">Entity identifier to remove.</param>
        /// <returns>True when an entity was removed.</returns>
        public bool Remove(EntityId entityId)
        {
            EnsureNotDisposed();
            SimEntity entity;
            if (!_entities.TryGetValue(entityId, out entity))
            {
                return false;
            }

            entity.MarkRemoved();
            PublishLifecycle(entity);
            _world.EntityRegistry.Unregister(entityId);
            _entities.Remove(entityId);
            _world.Logger.Log(
                SimulationLogLevel.Information,
                SimulationLogCategory.CoreError,
                nameof(EntityFactory),
                "P2.Entity.Removed",
                "Entity " + entityId + " was removed.",
                entityId);
            return true;
        }

        /// <summary>Marks all owned entities removed and releases factory ownership.</summary>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            foreach (SimEntity entity in _entities.Values)
            {
                entity.MarkRemoved();
                _world.EntityRegistry.Unregister(entity.Id);
            }

            _entities.Clear();
            _disposed = true;
        }

        private static bool IsSupportedDefinition(EntityDefinition definition)
        {
            return definition is ThreatDefinition
                || definition is InterceptorDefinition
                || definition is FacilityDefinition;
        }

        private double GetDisplayScale(EntityKind kind)
        {
            switch (kind)
            {
                case EntityKind.BallisticThreat: return _config.EntityDefaults.Threat.DisplayScale;
                case EntityKind.Interceptor: return _config.EntityDefaults.Interceptor.DisplayScale;
                case EntityKind.RadarFacility:
                case EntityKind.CommandCenterFacility:
                case EntityKind.LauncherFacility: return _config.EntityDefaults.Facility.DisplayScale;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private void PublishLifecycle(SimEntity entity)
        {
            _world.EventBus.Publish(new EntityLifecycleChangedEvent(
                _world.EventIdGenerator.NextId(),
                _world.Clock.TickIndex,
                _world.Clock.SimulationTimeSeconds,
                entity.Id,
                entity.LifecycleState));
        }

        private EntityCreationResult Reject(EntityCreationStatus status, string message)
        {
            _world.Logger.Log(
                SimulationLogLevel.Warning,
                SimulationLogCategory.CoreError,
                nameof(EntityFactory),
                "P2.Entity.CreationRejected",
                message);
            return new EntityCreationResult(status, null);
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(EntityFactory));
            }
        }
    }
}
