using System;
using System.Collections.Generic;
using GeoSim.Core;
using GeoSim.Domain.Entities;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Creates and owns entities declared by one validated Scenario.</summary>
    public sealed class ScenarioSpawner
    {
        private readonly SimulationWorld _world;
        private readonly ScenarioPlan _plan;
        private readonly EntityFactory _entityFactory;
        private readonly MovementController _movementController;
        private readonly Dictionary<string, EntityId> _entityIdsByInstance = new Dictionary<string, EntityId>(StringComparer.Ordinal);
        private readonly Dictionary<string, SimEntity> _entitiesByInstance = new Dictionary<string, SimEntity>(StringComparer.Ordinal);
        private readonly List<SimEntity> _creationOrder = new List<SimEntity>();
        private bool _initialSpawnAttempted;
        private bool _failed;

        /// <summary>Initializes the Scenario-owned creation service.</summary>
        public ScenarioSpawner(
            SimulationWorld world,
            ScenarioPlan plan,
            EntityFactory entityFactory,
            MovementController movementController)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _entityFactory = entityFactory ?? throw new ArgumentNullException(nameof(entityFactory));
            _movementController = movementController ?? throw new ArgumentNullException(nameof(movementController));
        }

        /// <summary>Gets the count of currently Scenario-owned entities.</summary>
        public int Count { get { return _creationOrder.Count; } }

        /// <summary>Creates all tick-zero entities in authored array order.</summary>
        public bool SpawnInitial()
        {
            if (_initialSpawnAttempted)
            {
                throw new InvalidOperationException("Initial Scenario entities have already been processed.");
            }

            _initialSpawnAttempted = true;
            for (int index = 0; index < _plan.Instances.Count; index++)
            {
                ValidatedScenarioInstance instance = _plan.Instances[index];
                if (instance.Definition.SpawnTick == 0 && !Spawn(instance))
                {
                    Rollback();
                    return false;
                }
            }

            return true;
        }

        /// <summary>Creates due future entities in authored source order.</summary>
        /// <param name="scenarioTickIndex">Current Scenario-relative tick.</param>
        /// <returns>True when every due entity was created.</returns>
        public bool SpawnDue(long scenarioTickIndex)
        {
            if (scenarioTickIndex < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(scenarioTickIndex));
            }

            if (_failed)
            {
                return false;
            }

            for (int index = 0; index < _plan.Instances.Count; index++)
            {
                ValidatedScenarioInstance instance = _plan.Instances[index];
                if (instance.Definition.SpawnTick <= 0
                    || instance.Definition.SpawnTick > scenarioTickIndex
                    || _entityIdsByInstance.ContainsKey(instance.Definition.InstanceKey))
                {
                    continue;
                }

                if (!Spawn(instance))
                {
                    Rollback();
                    return false;
                }
            }

            return true;
        }

        /// <summary>Attempts to resolve one already spawned Scenario instance.</summary>
        public bool TryGetEntity(string instanceKey, out SimEntity entity)
        {
            return _entitiesByInstance.TryGetValue(instanceKey, out entity);
        }

        /// <summary>Attempts to resolve the world identifier for one spawned Scenario instance.</summary>
        public bool TryGetEntityId(string instanceKey, out EntityId entityId)
        {
            return _entityIdsByInstance.TryGetValue(instanceKey, out entityId);
        }

        /// <summary>Gets active Scenario entities in deterministic creation order.</summary>
        public IReadOnlyList<SimEntity> GetEntitiesSnapshot()
        {
            return _creationOrder.ToArray();
        }

        /// <summary>Removes all currently Scenario-owned entities in reverse creation order.</summary>
        public bool Rollback()
        {
            bool succeeded = true;
            _failed = true;
            for (int index = _creationOrder.Count - 1; index >= 0; index--)
            {
                if (!_entityFactory.Remove(_creationOrder[index].Id))
                {
                    succeeded = false;
                }
            }

            _creationOrder.Clear();
            _entitiesByInstance.Clear();
            _entityIdsByInstance.Clear();
            return succeeded;
        }

        /// <summary>Removes current Scenario entities and prepares a same-World reset.</summary>
        public bool Reset()
        {
            bool removed = Rollback();
            _failed = false;
            _initialSpawnAttempted = false;
            return removed && SpawnInitial();
        }

        private bool Spawn(ValidatedScenarioInstance validatedInstance)
        {
            ScenarioEntityInstance instance = validatedInstance.Definition;
            EntityDefinition definition = _plan.EntityDefinitions[instance.DefinitionId];
            long tick = _world.Clock.TickIndex;
            double time = _world.Clock.SimulationTimeSeconds;
            var context = new EntityCreationContext(tick, time, definition.DefinitionId);
            EntityCreationResult creation = _entityFactory.Create(definition, validatedInstance.InitialPosition, context);
            if (!creation.Succeeded)
            {
                _world.Logger.Log(
                    SimulationLogLevel.Error,
                    SimulationLogCategory.InitializationError,
                    nameof(ScenarioSpawner),
                    "P3.Entity.SpawnRejected",
                    "Scenario entity creation failed with status " + creation.Status + ".");
                _failed = true;
                return false;
            }

            _entityIdsByInstance.Add(instance.InstanceKey, creation.Entity.Id);
            _entitiesByInstance.Add(instance.InstanceKey, creation.Entity);
            _creationOrder.Add(creation.Entity);

            if (instance.MovementProfileId != null)
            {
                MovementCommandResult result = _movementController.Attach(
                    creation.Entity,
                    new MovementProfileId(instance.MovementProfileId));
                if (!result.Succeeded)
                {
                    _world.Logger.Log(
                        SimulationLogLevel.Error,
                        SimulationLogCategory.InitializationError,
                        nameof(ScenarioSpawner),
                        "P3.Entity.SpawnRejected",
                        "Scenario movement attachment failed with status " + result.Status + ".",
                        creation.Entity.Id);
                    _failed = true;
                    return false;
                }
            }

            _world.EventBus.Publish(new EntitySpawnedEvent(
                _world.EventIdGenerator.NextId(),
                tick,
                time,
                _plan.Definition.ScenarioId,
                instance.InstanceKey,
                creation.Entity.Id,
                definition.DefinitionId));
            _world.Logger.Log(
                SimulationLogLevel.Information,
                SimulationLogCategory.CoreError,
                nameof(ScenarioSpawner),
                "P3.Entity.Spawned",
                "Scenario entity " + instance.InstanceKey + " was created.",
                creation.Entity.Id);
            return true;
        }
    }
}
