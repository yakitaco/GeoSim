using System;
using System.Collections.Generic;
using GeoSim.Core;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Describes the lifecycle state of one Scenario run.</summary>
    public enum ScenarioRunState
    {
        Ready,
        Running,
        Completed,
        Failed
    }

    /// <summary>Evaluates Scenario end conditions after movement at Stage L.</summary>
    public sealed class ScenarioRunController : ISimulationTickSystem
    {
        private readonly SimulationWorld _world;
        private readonly ScenarioPlan _plan;
        private readonly ScenarioSpawner _spawner;
        private readonly MovementController _movementController;
        private bool _endRequested;
        private long _scenarioStartClockTick;

        /// <summary>Initializes lifecycle and end-condition evaluation.</summary>
        public ScenarioRunController(
            SimulationWorld world,
            ScenarioPlan plan,
            ScenarioSpawner spawner,
            MovementController movementController)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
            _movementController = movementController ?? throw new ArgumentNullException(nameof(movementController));
        }

        /// <summary>Gets the current Scenario run state.</summary>
        public ScenarioRunState State { get; private set; } = ScenarioRunState.Ready;

        /// <summary>Gets the global clock tick at which the current Scenario run began.</summary>
        public long ScenarioStartClockTick { get { return _scenarioStartClockTick; } }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.Diagnostics; } }

        /// <inheritdoc />
        public int ExecutionOrder { get { return 100; } }

        /// <summary>Starts a fully spawned Scenario and activates tick-zero movement.</summary>
        public bool Start()
        {
            if (State != ScenarioRunState.Ready)
            {
                throw new InvalidOperationException("Only a ready Scenario can start.");
            }

            State = ScenarioRunState.Running;
            _scenarioStartClockTick = _world.Clock.TickIndex;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new ScenarioStartedEvent(
                eventId,
                _world.Clock.TickIndex,
                _world.Clock.SimulationTimeSeconds,
                _plan.Definition.ScenarioId));
            Log(SimulationLogLevel.Information, "P3.Scenario.Started", "Scenario started.", null, eventId);

            for (int index = 0; index < _plan.Instances.Count; index++)
            {
                ScenarioEntityInstance item = _plan.Instances[index].Definition;
                if (item.SpawnTick != 0 || item.MovementProfileId == null || item.MovementStartDelayTicks != 0)
                {
                    continue;
                }

                if (!_spawner.TryGetEntityId(item.InstanceKey, out EntityId entityId))
                {
                    FailAtCurrentTick("scenario.initialMovement.targetMissing");
                    return false;
                }

                MovementCommandResult result = _movementController.Start(entityId, new MovementProfileId(item.MovementProfileId));
                if (!result.Succeeded)
                {
                    FailAtCurrentTick("scenario.initialMovement.startFailed");
                    return false;
                }
            }

            return true;
        }

        /// <summary>Requests successful completion at the end of the current fixed tick.</summary>
        public void RequestEnd()
        {
            if (State == ScenarioRunState.Running)
            {
                _endRequested = true;
            }
        }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (State != ScenarioRunState.Running)
            {
                return;
            }

            IReadOnlyList<MovementSnapshot> movements = _movementController.GetSnapshots();
            for (int index = 0; index < movements.Count; index++)
            {
                if (movements[index].State == MovementState.Failed)
                {
                    Fail(context, "scenario.movement.failed");
                    return;
                }
            }

            long scenarioTick = context.TickIndex - _scenarioStartClockTick;
            if (scenarioTick < 0)
            {
                Fail(context, "scenario.clock.invalid");
                return;
            }

            ScenarioEndCondition endCondition = _plan.Definition.EndCondition;
            if (_endRequested
                || endCondition.Kind == ScenarioEndConditionKind.AtTick && scenarioTick >= endCondition.DueTick
                || endCondition.Kind == ScenarioEndConditionKind.AllMovementProfilesTerminal && AreAllMovingInstancesTerminal(movements))
            {
                Complete(context, _endRequested ? "scenario.explicitEnd" : "scenario.endCondition");
            }
        }

        /// <summary>Resets a terminal or running Scenario while the World clock is paused.</summary>
        public bool Reset()
        {
            if (_world.State != SimulationWorldState.Paused)
            {
                throw new InvalidOperationException("Scenario reset requires a paused World clock.");
            }

            if (State != ScenarioRunState.Running
                && State != ScenarioRunState.Completed
                && State != ScenarioRunState.Failed
                && State != ScenarioRunState.Ready)
            {
                return false;
            }

            _movementController.Clear();
            bool succeeded = _spawner.Reset();
            _endRequested = false;
            State = succeeded ? ScenarioRunState.Ready : ScenarioRunState.Failed;
            _scenarioStartClockTick = _world.Clock.TickIndex;
            if (succeeded)
            {
                Log(SimulationLogLevel.Information, "P3.Movement.Reset", "Scenario movement state was reset.");
            }

            return succeeded;
        }

        internal void Fail(SimulationTickContext context, string reasonCode)
        {
            if (State != ScenarioRunState.Running)
            {
                return;
            }

            State = ScenarioRunState.Failed;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Log(SimulationLogLevel.Error, "P3.Scenario.Failed", reasonCode, null, eventId);
            Publish(new ScenarioFailedEvent(
                eventId,
                context.TickIndex,
                context.SimulationTimeSeconds,
                _plan.Definition.ScenarioId,
                reasonCode));
        }

        internal void PublishEventTriggered(ScenarioEventDefinition item, SimulationTickContext context)
        {
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new ScenarioEventTriggeredEvent(
                eventId,
                context.TickIndex,
                context.SimulationTimeSeconds,
                _plan.Definition.ScenarioId,
                item.EventId,
                item.Sequence));
            Log(SimulationLogLevel.Information, "P3.Scenario.EventTriggered", item.EventId, null, eventId);
        }

        private bool AreAllMovingInstancesTerminal(IReadOnlyList<MovementSnapshot> movements)
        {
            int expected = 0;
            int spawned = 0;
            var states = new Dictionary<EntityId, MovementState>(movements.Count);
            for (int index = 0; index < movements.Count; index++)
            {
                states[movements[index].EntityId] = movements[index].State;
            }

            for (int index = 0; index < _plan.Instances.Count; index++)
            {
                ScenarioEntityInstance instance = _plan.Instances[index].Definition;
                if (instance.MovementProfileId == null)
                {
                    continue;
                }

                expected++;
                EntityId entityId;
                if (!_spawner.TryGetEntityId(instance.InstanceKey, out entityId))
                {
                    continue;
                }

                spawned++;
                MovementState state;
                if (!states.TryGetValue(entityId, out state)
                    || state != MovementState.Completed && state != MovementState.Cancelled)
                {
                    return false;
                }
            }

            return expected > 0 && expected == spawned;
        }

        private void Complete(SimulationTickContext context, string reasonCode)
        {
            State = ScenarioRunState.Completed;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Log(SimulationLogLevel.Information, "P3.Scenario.Completed", reasonCode, null, eventId);
            Publish(new ScenarioCompletedEvent(
                eventId,
                context.TickIndex,
                context.SimulationTimeSeconds,
                _plan.Definition.ScenarioId,
                reasonCode));
        }

        private void FailAtCurrentTick(string reasonCode)
        {
            State = ScenarioRunState.Failed;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Log(SimulationLogLevel.Error, "P3.Scenario.Failed", reasonCode, null, eventId);
            Publish(new ScenarioFailedEvent(
                eventId,
                _world.Clock.TickIndex,
                _world.Clock.SimulationTimeSeconds,
                _plan.Definition.ScenarioId,
                reasonCode));
        }

        private void Log(
            SimulationLogLevel level,
            string code,
            string message,
            EntityId? sourceId = null,
            SimulationEventId? eventId = null)
        {
            _world.Logger.Log(
                level,
                SimulationLogCategory.CoreError,
                nameof(ScenarioRunController),
                code,
                message,
                sourceId,
                eventId);
        }

        private void Publish<TEvent>(TEvent simulationEvent)
            where TEvent : ISimulationEvent
        {
            _world.EventBus.Publish(simulationEvent);
        }
    }
}
