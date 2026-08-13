using System;
using System.Collections.Generic;
using GeoSim.Configuration;
using GeoSim.Core;
using GeoSim.Domain.Entities;
using GeoSim.Domain.Scenario;
using GeoSim.Environment.Command;
using GeoSim.Environment.Engagement;
using GeoSim.Environment.Launcher;
using GeoSim.Geography;
using GeoSim.UnityAdapters.Rendering;

namespace GeoSim.UnityAdapters.Engagement
{
    /// <summary>Runs preauthored interceptor presentation profiles and owns their transient entities.</summary>
    public sealed class InterceptorMissionController : IInterceptorMissionService, ISimulationTickSystem
    {
        private readonly SimulationWorld _world;
        private readonly ScenarioPlan _plan;
        private readonly EntityFactory _entityFactory;
        private readonly MovementConfig _movementConfig;
        private readonly GeodesicCalculator _geodesicCalculator;
        private readonly MissionMovementTickSystem _movementSystem;
        private readonly EntityVisualAdapter _visualAdapter;
        private readonly string _interceptorDefinitionId;
        private readonly int _timeoutTicks;
        private readonly Dictionary<EngagementOrderId, MissionEntry> _entries = new Dictionary<EngagementOrderId, MissionEntry>();
        private readonly List<EngagementOrderId> _orderedIds = new List<EngagementOrderId>();
        private bool _disposed;

        /// <summary>Initializes an isolated movement and presentation owner for interceptor missions.</summary>
        public InterceptorMissionController(
            SimulationWorld world,
            ScenarioPlan plan,
            EntityFactory entityFactory,
            MovementConfig movementConfig,
            string interceptorDefinitionId,
            int timeoutTicks,
            EntityVisualAdapter visualAdapter,
            GeodesicCalculator geodesicCalculator)
        {
            _world = world ?? throw new ArgumentNullException(nameof(world));
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            _entityFactory = entityFactory ?? throw new ArgumentNullException(nameof(entityFactory));
            if (movementConfig == null)
            {
                throw new ArgumentNullException(nameof(movementConfig));
            }

            if (string.IsNullOrEmpty(interceptorDefinitionId))
            {
                throw new ArgumentException("An interceptor definition identifier is required.", nameof(interceptorDefinitionId));
            }

            if (timeoutTicks < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(timeoutTicks));
            }

            _interceptorDefinitionId = interceptorDefinitionId;
            _timeoutTicks = timeoutTicks;
            _visualAdapter = visualAdapter ?? throw new ArgumentNullException(nameof(visualAdapter));
            _movementConfig = new MovementConfig
            {
                DefaultPlaybackSpeedScale = movementConfig.DefaultPlaybackSpeedScale,
                MinimumPlaybackSpeedScale = movementConfig.MinimumPlaybackSpeedScale,
                MaximumPlaybackSpeedScale = movementConfig.MaximumPlaybackSpeedScale,
                MaximumWaypointsPerProfile = movementConfig.MaximumWaypointsPerProfile,
                MaximumProfileDurationTicks = movementConfig.MaximumProfileDurationTicks
            };
            _geodesicCalculator = geodesicCalculator ?? throw new ArgumentNullException(nameof(geodesicCalculator));
            _movementSystem = new MissionMovementTickSystem(this);
        }

        /// <inheritdoc />
        public SimulationStage Stage { get { return SimulationStage.RenderSync; } }
        /// <inheritdoc />
        public int ExecutionOrder { get { return 1; } }
        /// <summary>Gets the isolated Stage C movement system for presentation profiles.</summary>
        public ISimulationTickSystem MovementSystem { get { return _movementSystem; } }
        /// <inheritdoc />
        public event Action<InterceptorMissionSignal> MissionSignaled;

        /// <inheritdoc />
        public InterceptorMissionStartResult TryStart(
            EngagementOrderId orderId,
            LauncherFacilityPose launchPose,
            MovementProfileId profileId,
            long launchTick)
        {
            EnsureNotDisposed();
            if (!orderId.IsValid || launchPose == null || !profileId.IsValid || launchTick < 0
                || !launchPose.IsOperational)
            {
                return StartResult(InterceptorMissionStartStatus.InvalidPose, default(EntityId));
            }

            if (_entries.ContainsKey(orderId))
            {
                return StartResult(InterceptorMissionStartStatus.DuplicateOrder, default(EntityId));
            }

            MovementProfileDefinition profile;
            if (!_plan.MovementProfiles.TryGetValue(profileId, out profile)
                || profile.Waypoints.Count == 0
                || !profile.Waypoints[0].Position.Equals(launchPose.Position))
            {
                return StartResult(InterceptorMissionStartStatus.UnknownProfile, default(EntityId));
            }

            EntityDefinition definition;
            if (!_plan.EntityDefinitions.TryGetValue(_interceptorDefinitionId, out definition)
                || !(definition is InterceptorDefinition))
            {
                return StartResult(InterceptorMissionStartStatus.EntityCreationFailed, default(EntityId));
            }

            var movementController = new MovementController(
                _world,
                _plan,
                _movementConfig,
                _geodesicCalculator,
                1);
            var creationContext = new EntityCreationContext(
                _world.Clock.TickIndex,
                _world.Clock.SimulationTimeSeconds,
                definition.DefinitionId);
            EntityCreationResult created = _entityFactory.Create(
                definition,
                launchPose.Position,
                creationContext);
            if (!created.Succeeded)
            {
                return StartResult(InterceptorMissionStartStatus.EntityCreationFailed, default(EntityId));
            }

            MovementCommandResult attached = movementController.Attach(created.Entity, profileId);
            if (!attached.Succeeded)
            {
                _entityFactory.Remove(created.Entity.Id);
                return StartResult(InterceptorMissionStartStatus.MovementAttachmentFailed, default(EntityId));
            }

            MovementCommandResult started = movementController.Start(created.Entity.Id, profileId);
            if (!started.Succeeded)
            {
                _entityFactory.Remove(created.Entity.Id);
                return StartResult(InterceptorMissionStartStatus.MovementAttachmentFailed, default(EntityId));
            }

            var entry = new MissionEntry(orderId, launchPose.FacilityId, created.Entity, movementController, launchTick);
            _entries.Add(orderId, entry);
            _orderedIds.Add(orderId);
            _orderedIds.Sort();
            PublishMissionState(entry, InterceptorMissionState.Running, launchTick, _world.Clock.SimulationTimeSeconds);
            return StartResult(InterceptorMissionStartStatus.Succeeded, created.Entity.Id);
        }

        /// <inheritdoc />
        public bool RequestCancellation(EngagementOrderId orderId, EngagementResultReason reason)
        {
            EnsureNotDisposed();
            MissionEntry entry;
            if (!_entries.TryGetValue(orderId, out entry)
                || (reason != EngagementResultReason.PlayerCancelled && reason != EngagementResultReason.ScenarioCancelled))
            {
                return false;
            }

            entry.CancellationReason = reason;
            MovementCommandResult result = entry.MovementController.Cancel(entry.Entity.Id);
            return result.Succeeded;
        }

        /// <inheritdoc />
        public void Cleanup(EngagementOrderId orderId)
        {
            EnsureNotDisposed();
            MissionEntry entry;
            if (!_entries.TryGetValue(orderId, out entry))
            {
                return;
            }

            _entries.Remove(orderId);
            _orderedIds.Remove(orderId);
            MovementState movementState;
            if (entry.MovementController.TryGetState(entry.Entity.Id, out movementState)
                && (movementState == MovementState.Ready
                    || movementState == MovementState.Running
                    || movementState == MovementState.Paused))
            {
                entry.MovementController.Cancel(entry.Entity.Id);
            }

            _entityFactory.Remove(entry.Entity.Id);
            _visualAdapter.Destroy(entry.Entity.Id);
        }

        /// <inheritdoc />
        public void Tick(SimulationTickContext context)
        {
            EnsureNotDisposed();
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            foreach (EngagementOrderId orderId in _orderedIds)
            {
                MissionEntry entry = _entries[orderId];
                if (entry.SignalSent)
                {
                    continue;
                }

                if (!_visualAdapter.Create(entry.Entity) && !_visualAdapter.Synchronize(entry.Entity))
                {
                    Signal(entry, new EngagementMissionSignal(
                        EngagementMissionSignalKind.Failed,
                        EngagementResultReason.PresentationFailure),
                        context);
                    continue;
                }

                MovementState state;
                if (!entry.MovementController.TryGetState(entry.Entity.Id, out state))
                {
                    Signal(entry, new EngagementMissionSignal(
                        EngagementMissionSignalKind.Failed,
                        EngagementResultReason.PresentationFailure),
                        context);
                    continue;
                }

                if (state == MovementState.Completed)
                {
                    Signal(entry, new EngagementMissionSignal(
                        EngagementMissionSignalKind.Completed,
                        EngagementResultReason.GameRuleSuccess),
                        context);
                }
                else if (state == MovementState.Cancelled)
                {
                    EngagementResultReason reason = entry.CancellationReason
                        ?? EngagementResultReason.PlayerCancelled;
                    Signal(entry, new EngagementMissionSignal(
                        EngagementMissionSignalKind.Cancelled,
                        reason),
                        context);
                }
                else if (state == MovementState.Failed)
                {
                    Signal(entry, new EngagementMissionSignal(
                        EngagementMissionSignalKind.Failed,
                        EngagementResultReason.PresentationFailure),
                        context);
                }
                else if (context.TickIndex >= AddTicks(entry.LaunchTick, _timeoutTicks))
                {
                    entry.MovementController.Cancel(entry.Entity.Id);
                    Signal(entry, new EngagementMissionSignal(
                        EngagementMissionSignalKind.TimedOut,
                        EngagementResultReason.MissionTimeout),
                        context);
                }
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            while (_orderedIds.Count > 0)
            {
                Cleanup(_orderedIds[_orderedIds.Count - 1]);
            }

            _disposed = true;
            MissionSignaled = null;
        }

        private void Signal(MissionEntry entry, EngagementMissionSignal signal, SimulationTickContext context)
        {
            entry.SignalSent = true;
            PublishMissionState(entry, ConvertState(signal.Kind), context.TickIndex, context.SimulationTimeSeconds);
            Action<InterceptorMissionSignal> handler = MissionSignaled;
            if (handler == null)
            {
                return;
            }

            var notification = new InterceptorMissionSignal(entry.OrderId, entry.Entity.Id, signal);
            foreach (Delegate subscriber in handler.GetInvocationList())
            {
                try
                {
                    ((Action<InterceptorMissionSignal>)subscriber)(notification);
                }
                catch (Exception exception)
                {
                    _world.Logger.Log(
                        SimulationLogLevel.Error,
                        SimulationLogCategory.EventError,
                        nameof(InterceptorMissionController),
                        "P6.Mission.SignalSubscriberFailed",
                        "A mission signal subscriber failed.",
                        entry.LauncherId,
                        exception: exception);
                }
            }
        }

        private void PublishMissionState(MissionEntry entry, InterceptorMissionState state, long tickIndex, double timeSeconds)
        {
            _world.EventBus.Publish(new InterceptorMissionChangedEvent(
                _world.EventIdGenerator.NextId(),
                tickIndex,
                timeSeconds,
                entry.LauncherId,
                entry.OrderId,
                entry.Entity.Id,
                state));
        }

        private static InterceptorMissionState ConvertState(EngagementMissionSignalKind kind)
        {
            switch (kind)
            {
                case EngagementMissionSignalKind.Completed: return InterceptorMissionState.Completed;
                case EngagementMissionSignalKind.Cancelled: return InterceptorMissionState.Cancelled;
                case EngagementMissionSignalKind.TimedOut: return InterceptorMissionState.TimedOut;
                case EngagementMissionSignalKind.Failed: return InterceptorMissionState.Failed;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        private static InterceptorMissionStartResult StartResult(InterceptorMissionStartStatus status, EntityId entityId)
        {
            return new InterceptorMissionStartResult(status, entityId);
        }

        private void TickMovement(SimulationTickContext context)
        {
            foreach (EngagementOrderId orderId in _orderedIds)
            {
                MissionEntry entry = _entries[orderId];
                entry.MovementController.Tick(context);
            }
        }

        private static long AddTicks(long tick, int amount)
        {
            return tick > long.MaxValue - amount ? long.MaxValue : tick + amount;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(InterceptorMissionController));
            }
        }

        private sealed class MissionEntry
        {
            public MissionEntry(
                EngagementOrderId orderId,
                EntityId launcherId,
                SimEntity entity,
                MovementController movementController,
                long launchTick)
            {
                OrderId = orderId;
                LauncherId = launcherId;
                Entity = entity;
                MovementController = movementController;
                LaunchTick = launchTick;
            }

            public EngagementOrderId OrderId { get; }
            public EntityId LauncherId { get; }
            public SimEntity Entity { get; }
            public MovementController MovementController { get; }
            public long LaunchTick { get; }
            public EngagementResultReason? CancellationReason { get; set; }
            public bool SignalSent { get; set; }
        }

        private sealed class MissionMovementTickSystem : ISimulationTickSystem
        {
            private readonly InterceptorMissionController _owner;

            public MissionMovementTickSystem(InterceptorMissionController owner)
            {
                _owner = owner;
            }

            public SimulationStage Stage { get { return SimulationStage.GameMovement; } }
            public int ExecutionOrder { get { return 1; } }

            public void Tick(SimulationTickContext context)
            {
                _owner.EnsureNotDisposed();
                _owner.TickMovement(context ?? throw new ArgumentNullException(nameof(context)));
            }
        }
    }
}
