using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Geography;

namespace GeoSim.Domain.Scenario
{
    /// <summary>Describes the state of one attached movement profile.</summary>
    public enum MovementState
    {
        Ready,
        Running,
        Paused,
        Completed,
        Cancelled,
        Failed
    }

    /// <summary>Describes the result of a movement command.</summary>
    public enum MovementCommandStatus
    {
        Succeeded,
        UnknownEntity,
        UnknownProfile,
        AlreadyAttached,
        InvalidState,
        InvalidPlaybackSpeedScale,
        ProfileInvalid
    }

    /// <summary>Contains one movement command result.</summary>
    public sealed class MovementCommandResult
    {
        internal MovementCommandResult(MovementCommandStatus status)
        {
            Status = status;
        }

        /// <summary>Gets the command outcome.</summary>
        public MovementCommandStatus Status { get; }

        /// <summary>Gets whether the command succeeded.</summary>
        public bool Succeeded { get { return Status == MovementCommandStatus.Succeeded; } }
    }

    /// <summary>Advances per-entity game waypoint profiles at fixed Stage C ticks.</summary>
    public sealed class MovementController : ISimulationTickSystem
    {
        private readonly SimulationWorld _world;
        private readonly string _scenarioId;
        private readonly IReadOnlyDictionary<MovementProfileId, MovementProfileDefinition> _definitions;
        private readonly MovementConfig _config;
        private readonly GeodesicCalculator _geodesicCalculator;
        private readonly int _executionOrder;
        private readonly Dictionary<EntityId, MovementInstance> _instances = new Dictionary<EntityId, MovementInstance>();
        private readonly List<MovementInstance> _orderedInstances = new List<MovementInstance>();

        /// <summary>Initializes movement state and immutable profile definitions.</summary>
        public MovementController(
            SimulationWorld world,
            ScenarioPlan plan,
            MovementConfig config,
            GeodesicCalculator geodesicCalculator)
            : this(world, plan, config, geodesicCalculator, 0)
        {
        }

        /// <summary>Initializes a movement system with a stable order within Stage C.</summary>
        public MovementController(
            SimulationWorld world,
            ScenarioPlan plan,
            MovementConfig config,
            GeodesicCalculator geodesicCalculator,
            int executionOrder)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            if (plan == null)
            {
                throw new ArgumentNullException(nameof(plan));
            }

            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            _scenarioId = plan.Definition.ScenarioId;
            _definitions = plan.MovementProfiles;
            _config = new MovementConfig
            {
                DefaultPlaybackSpeedScale = config.DefaultPlaybackSpeedScale,
                MinimumPlaybackSpeedScale = config.MinimumPlaybackSpeedScale,
                MaximumPlaybackSpeedScale = config.MaximumPlaybackSpeedScale,
                MaximumWaypointsPerProfile = config.MaximumWaypointsPerProfile,
                MaximumProfileDurationTicks = config.MaximumProfileDurationTicks
            };
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
            _executionOrder = executionOrder;
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.GameMovement; } }

        /// <inheritdoc />
        public int ExecutionOrder { get { return _executionOrder; } }

        /// <summary>Attaches a fresh per-entity cursor to a validated movement profile.</summary>
        public MovementCommandResult Attach(SimEntity entity, MovementProfileId profileId)
        {
            if (entity == null)
            {
                throw new ArgumentNullException(nameof(entity));
            }

            if (_instances.ContainsKey(entity.Id))
            {
                return Result(MovementCommandStatus.AlreadyAttached);
            }

            MovementProfileDefinition definition;
            if (!_definitions.TryGetValue(profileId, out definition))
            {
                return Result(MovementCommandStatus.UnknownProfile);
            }

            try
            {
                var profile = new WaypointPathProfile(profileId, entity.Position, definition, _geodesicCalculator);
                var instance = new MovementInstance(entity, profile, _config.DefaultPlaybackSpeedScale);
                _instances.Add(entity.Id, instance);
                _orderedInstances.Add(instance);
                return Result(MovementCommandStatus.Succeeded);
            }
            catch (ArgumentException)
            {
                return Result(MovementCommandStatus.ProfileInvalid);
            }
            catch (ArithmeticException)
            {
                return Result(MovementCommandStatus.ProfileInvalid);
            }
        }

        /// <summary>Starts a ready movement cursor when its profile identity matches.</summary>
        public MovementCommandResult Start(EntityId entityId, MovementProfileId profileId)
        {
            MovementInstance instance;
            if (!_instances.TryGetValue(entityId, out instance))
            {
                return Result(MovementCommandStatus.UnknownEntity);
            }

            if (instance.Profile.Id != profileId)
            {
                return Result(MovementCommandStatus.UnknownProfile);
            }

            if (instance.State != MovementState.Ready)
            {
                return Result(MovementCommandStatus.InvalidState);
            }

            instance.State = MovementState.Running;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new MovementStartedEvent(
                eventId,
                _world.Clock.TickIndex,
                _world.Clock.SimulationTimeSeconds,
                _scenarioId,
                entityId,
                profileId));
            Log(SimulationLogLevel.Information, "P3.Movement.Started", "Movement profile started.", entityId, eventId);
            return Result(MovementCommandStatus.Succeeded);
        }

        /// <summary>Pauses a running movement cursor.</summary>
        public MovementCommandResult Pause(EntityId entityId)
        {
            MovementInstance instance;
            if (!_instances.TryGetValue(entityId, out instance))
            {
                return Result(MovementCommandStatus.UnknownEntity);
            }

            if (instance.State != MovementState.Running)
            {
                return Result(MovementCommandStatus.InvalidState);
            }

            instance.State = MovementState.Paused;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new MovementPausedEvent(
                eventId, _world.Clock.TickIndex, _world.Clock.SimulationTimeSeconds,
                _scenarioId, entityId, instance.Profile.Id));
            Log(SimulationLogLevel.Information, "P3.Movement.Paused", "Movement profile paused.", entityId, eventId);
            return Result(MovementCommandStatus.Succeeded);
        }

        /// <summary>Resumes a paused movement cursor.</summary>
        public MovementCommandResult Resume(EntityId entityId)
        {
            MovementInstance instance;
            if (!_instances.TryGetValue(entityId, out instance))
            {
                return Result(MovementCommandStatus.UnknownEntity);
            }

            if (instance.State != MovementState.Paused)
            {
                return Result(MovementCommandStatus.InvalidState);
            }

            instance.State = MovementState.Running;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new MovementResumedEvent(
                eventId, _world.Clock.TickIndex, _world.Clock.SimulationTimeSeconds,
                _scenarioId, entityId, instance.Profile.Id));
            Log(SimulationLogLevel.Information, "P3.Movement.Resumed", "Movement profile resumed.", entityId, eventId);
            return Result(MovementCommandStatus.Succeeded);
        }

        /// <summary>Cancels a non-terminal movement cursor.</summary>
        public MovementCommandResult Cancel(EntityId entityId)
        {
            MovementInstance instance;
            if (!_instances.TryGetValue(entityId, out instance))
            {
                return Result(MovementCommandStatus.UnknownEntity);
            }

            if (instance.State == MovementState.Cancelled)
            {
                return Result(MovementCommandStatus.Succeeded);
            }

            if (instance.State != MovementState.Ready
                && instance.State != MovementState.Running
                && instance.State != MovementState.Paused)
            {
                return Result(MovementCommandStatus.InvalidState);
            }

            instance.State = MovementState.Cancelled;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new MovementCancelledEvent(
                eventId, _world.Clock.TickIndex, _world.Clock.SimulationTimeSeconds,
                _scenarioId, entityId, instance.Profile.Id, "movement.cancelled"));
            Log(SimulationLogLevel.Information, "P3.Movement.Cancelled", "Movement profile cancelled.", entityId, eventId);
            return Result(MovementCommandStatus.Succeeded);
        }

        /// <summary>Changes game progress scale without changing simulation time scale.</summary>
        public MovementCommandResult SetPlaybackSpeedScale(EntityId entityId, double scale)
        {
            if (double.IsNaN(scale) || double.IsInfinity(scale))
            {
                throw new ArgumentOutOfRangeException(nameof(scale));
            }

            MovementInstance instance;
            if (!_instances.TryGetValue(entityId, out instance))
            {
                return Result(MovementCommandStatus.UnknownEntity);
            }

            if (scale < _config.MinimumPlaybackSpeedScale || scale > _config.MaximumPlaybackSpeedScale)
            {
                return Result(MovementCommandStatus.InvalidPlaybackSpeedScale);
            }

            if (instance.State != MovementState.Ready
                && instance.State != MovementState.Running
                && instance.State != MovementState.Paused)
            {
                return Result(MovementCommandStatus.InvalidState);
            }

            instance.PlaybackSpeedScale = scale;
            return Result(MovementCommandStatus.Succeeded);
        }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            for (int index = 0; index < _orderedInstances.Count; index++)
            {
                MovementInstance instance = _orderedInstances[index];
                if (instance.State != MovementState.Running)
                {
                    continue;
                }

                double nextElapsed = instance.ElapsedProfileTicks + instance.PlaybackSpeedScale;
                if (double.IsNaN(nextElapsed) || double.IsInfinity(nextElapsed))
                {
                    Fail(instance, context, "movement.progress.invalid");
                    continue;
                }

                MovementEvaluation evaluation;
                try
                {
                    evaluation = instance.Profile.Evaluate(nextElapsed);
                }
                catch (ArgumentException)
                {
                    Fail(instance, context, "movement.evaluation.invalid");
                    continue;
                }
                catch (ArithmeticException)
                {
                    Fail(instance, context, "movement.evaluation.geodesic");
                    continue;
                }

                instance.ElapsedProfileTicks = nextElapsed;
                for (int waypointIndex = instance.ReachedWaypointCount;
                    waypointIndex < evaluation.ReachedWaypointCount;
                    waypointIndex++)
                {
                    SimulationEventId eventId = _world.EventIdGenerator.NextId();
                    Publish(new WaypointReachedEvent(
                        eventId,
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        _scenarioId,
                        instance.Entity.Id,
                        instance.Profile.Id,
                        waypointIndex));
                    Log(
                        SimulationLogLevel.Information,
                        "P3.Movement.WaypointReached",
                        "Movement reached waypoint " + waypointIndex + ".",
                        instance.Entity.Id,
                        eventId);
                }

                instance.ReachedWaypointCount = evaluation.ReachedWaypointCount;
                if (!instance.Entity.Position.Equals(evaluation.Position))
                {
                    ((IEntityPositionWriter)instance.Entity).SetPositionFromMovement(evaluation.Position, context);
                    Publish(new EntityPositionChangedEvent(
                        _world.EventIdGenerator.NextId(),
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        _scenarioId,
                        instance.Entity.Id));
                }

                if (evaluation.IsCompleted)
                {
                    instance.State = MovementState.Completed;
                    SimulationEventId eventId = _world.EventIdGenerator.NextId();
                    Publish(new MovementCompletedEvent(
                        eventId,
                        context.TickIndex,
                        context.SimulationTimeSeconds,
                        _scenarioId,
                        instance.Entity.Id,
                        instance.Profile.Id));
                    Log(
                        SimulationLogLevel.Information,
                        "P3.Movement.Completed",
                        "Movement profile completed.",
                        instance.Entity.Id,
                        eventId);
                }
            }
        }

        internal IReadOnlyList<MovementSnapshot> GetSnapshots()
        {
            var snapshots = new List<MovementSnapshot>(_orderedInstances.Count);
            foreach (MovementInstance instance in _orderedInstances)
            {
                snapshots.Add(new MovementSnapshot(instance.Entity.Id, instance.Profile.Id, instance.State));
            }

            return snapshots.AsReadOnly();
        }

        /// <summary>Attempts to retrieve the current state for one attached Entity movement.</summary>
        public bool TryGetState(EntityId entityId, out MovementState state)
        {
            MovementInstance instance;
            if (_instances.TryGetValue(entityId, out instance))
            {
                state = instance.State;
                return true;
            }

            state = default(MovementState);
            return false;
        }

        internal void Clear()
        {
            _instances.Clear();
            _orderedInstances.Clear();
        }

        internal bool Detach(EntityId entityId)
        {
            MovementInstance instance;
            if (!_instances.TryGetValue(entityId, out instance))
            {
                return false;
            }

            _instances.Remove(entityId);
            _orderedInstances.Remove(instance);
            return true;
        }

        private void Fail(MovementInstance instance, SimulationTickContext context, string reasonCode)
        {
            instance.State = MovementState.Failed;
            SimulationEventId eventId = _world.EventIdGenerator.NextId();
            Publish(new MovementFailedEvent(
                eventId,
                context.TickIndex,
                context.SimulationTimeSeconds,
                _scenarioId,
                instance.Entity.Id,
                instance.Profile.Id,
                reasonCode));
            Log(SimulationLogLevel.Error, "P3.Movement.Failed", reasonCode, instance.Entity.Id, eventId);
        }

        private void Log(
            SimulationLogLevel level,
            string code,
            string message,
            EntityId entityId,
            SimulationEventId? eventId = null)
        {
            _world.Logger.Log(
                level,
                SimulationLogCategory.CoreError,
                nameof(MovementController),
                code,
                message,
                entityId,
                eventId);
        }

        private void Publish<TEvent>(TEvent simulationEvent)
            where TEvent : ISimulationEvent
        {
            _world.EventBus.Publish(simulationEvent);
        }

        private static MovementCommandResult Result(MovementCommandStatus status)
        {
            return new MovementCommandResult(status);
        }

        private sealed class MovementInstance
        {
            public MovementInstance(SimEntity entity, IMovementProfile profile, double playbackSpeedScale)
            {
                Entity = entity;
                Profile = profile;
                PlaybackSpeedScale = playbackSpeedScale;
                State = MovementState.Ready;
            }

            public SimEntity Entity { get; }
            public IMovementProfile Profile { get; }
            public MovementState State { get; set; }
            public double ElapsedProfileTicks { get; set; }
            public int ReachedWaypointCount { get; set; }
            public double PlaybackSpeedScale { get; set; }
        }
    }

    /// <summary>Exposes the stable movement state needed by Scenario completion checks.</summary>
    public sealed class MovementSnapshot
    {
        internal MovementSnapshot(EntityId entityId, MovementProfileId profileId, MovementState state)
        {
            EntityId = entityId;
            ProfileId = profileId;
            State = state;
        }

        /// <summary>Gets the moved entity identifier.</summary>
        public EntityId EntityId { get; }
        /// <summary>Gets the reusable profile identifier.</summary>
        public MovementProfileId ProfileId { get; }
        /// <summary>Gets the current movement state.</summary>
        public MovementState State { get; }
    }
}
