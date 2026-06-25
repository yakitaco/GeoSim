using System;
using System.Collections.Generic;
using GeoSim.Core;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Executes deterministic Scenario spawns and actions at Stage B.</summary>
    public sealed class ScenarioEventScheduler : ISimulationTickSystem
    {
        private readonly ScenarioPlan _plan;
        private readonly ScenarioSpawner _spawner;
        private readonly MovementController _movementController;
        private readonly ScenarioRunController _runController;
        private readonly List<ScenarioEventDefinition> _events;

        /// <summary>Initializes ordered event and spawn scheduling.</summary>
        public ScenarioEventScheduler(
            ScenarioPlan plan,
            ScenarioSpawner spawner,
            MovementController movementController,
            ScenarioRunController runController)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _spawner = spawner ?? throw new ArgumentNullException(nameof(spawner));
            _movementController = movementController ?? throw new ArgumentNullException(nameof(movementController));
            _runController = runController ?? throw new ArgumentNullException(nameof(runController));
            _events = new List<ScenarioEventDefinition>(_plan.Definition.Events);
            _events.Sort((left, right) =>
            {
                int tickOrder = left.DueTick.CompareTo(right.DueTick);
                return tickOrder != 0 ? tickOrder : left.Sequence.CompareTo(right.Sequence);
            });
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.ScenarioEvents; } }

        /// <inheritdoc />
        public int ExecutionOrder { get { return 0; } }

        /// <summary>Executes due spawns, movement starts, and authored actions.</summary>
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (_runController.State != ScenarioRunState.Running)
            {
                return;
            }

            long scenarioTickIndex = context.TickIndex - _runController.ScenarioStartClockTick;
            if (scenarioTickIndex < 0)
            {
                _runController.Fail(context, "scenario.clock.invalid");
                return;
            }

            if (!_spawner.SpawnDue(scenarioTickIndex))
            {
                _runController.Fail(context, "scenario.spawn.failed");
                return;
            }

            if (!StartDueProfiles(scenarioTickIndex, context))
            {
                return;
            }

            for (int index = 0; index < _events.Count; index++)
            {
                ScenarioEventDefinition item = _events[index];
                if (item.DueTick < scenarioTickIndex)
                {
                    continue;
                }

                if (item.DueTick > scenarioTickIndex)
                {
                    break;
                }

                if (!ApplyEvent(item, context))
                {
                    return;
                }
            }
        }

        private bool StartDueProfiles(long scenarioTickIndex, SimulationTickContext context)
        {
            for (int index = 0; index < _plan.Instances.Count; index++)
            {
                ScenarioEntityInstance item = _plan.Instances[index].Definition;
                if (item.MovementProfileId == null)
                {
                    continue;
                }

                long dueTick;
                try
                {
                    dueTick = checked(item.SpawnTick + item.MovementStartDelayTicks);
                }
                catch (OverflowException)
                {
                    _runController.Fail(context, "scenario.movementStart.overflow");
                    return false;
                }

                if (dueTick > scenarioTickIndex)
                {
                    continue;
                }

                if (!_spawner.TryGetEntityId(item.InstanceKey, out EntityId entityId))
                {
                    continue;
                }

                MovementState state;
                if (!_movementController.TryGetState(entityId, out state))
                {
                    _runController.Fail(context, "scenario.movementStart.profileMissing");
                    return false;
                }

                if (state != MovementState.Ready)
                {
                    continue;
                }

                MovementCommandResult result = _movementController.Start(entityId, new MovementProfileId(item.MovementProfileId));
                if (!result.Succeeded)
                {
                    _runController.Fail(context, "scenario.movementStart.failed");
                    return false;
                }
            }

            return true;
        }

        private bool ApplyEvent(ScenarioEventDefinition item, SimulationTickContext context)
        {
            if (item.Kind == ScenarioEventKind.EndScenario)
            {
                _runController.RequestEnd();
            }
            else
            {
                if (!_spawner.TryGetEntityId(item.InstanceKey, out EntityId entityId))
                {
                    _runController.Fail(context, "scenario.event.targetMissing");
                    return false;
                }

                MovementCommandResult result;
                switch (item.Kind)
                {
                    case ScenarioEventKind.PauseMovement:
                        result = _movementController.Pause(entityId);
                        break;
                    case ScenarioEventKind.ResumeMovement:
                        result = _movementController.Resume(entityId);
                        break;
                    case ScenarioEventKind.CancelMovement:
                        result = _movementController.Cancel(entityId);
                        break;
                    default:
                        _runController.Fail(context, "scenario.event.kind.invalid");
                        return false;
                }

                if (!result.Succeeded)
                {
                    _runController.Fail(context, "scenario.event.action.invalid");
                    return false;
                }
            }

            _runController.PublishEventTriggered(item, context);
            return true;
        }
    }
}
